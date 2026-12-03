import csv
import json
import time
from pathlib import Path

import numpy as np
from PIL import Image, ImageEnhance, ImageOps
from sklearn.metrics import (
    accuracy_score,
    classification_report,
    confusion_matrix,
    f1_score,
    precision_score,
    recall_score,
)
from sklearn.neighbors import KNeighborsClassifier
from sklearn.pipeline import make_pipeline
from sklearn.preprocessing import StandardScaler
from sklearn.svm import SVC

try:
    import torch
    import torch.nn as nn
    from torch.utils.data import DataLoader, Dataset
    from torchvision import models, transforms

    HAS_TORCH = True
except ImportError:
    HAS_TORCH = False

BASE_DIR = Path(__file__).resolve().parent
PROCESSED_DIR = BASE_DIR / "data" / "processed"
MANIFEST_PATH = PROCESSED_DIR / "manifest.csv"
CHECKPOINTS_DIR = BASE_DIR / "checkpoints"

CLASSES = ["bibit", "surat", "figur"]
LABEL_TO_IDX = {name: idx for idx, name in enumerate(CLASSES)}
IDX_TO_LABEL = {idx: name for idx, name in enumerate(CLASSES)}
IMG_SIZE = (128, 128)


def load_manifest() -> list[dict]:
    if not MANIFEST_PATH.exists():
        raise FileNotFoundError(
            f"Manifest belum ditemukan di {MANIFEST_PATH}. Jalankan dulu: py -3.12 prepare_dataset.py"
        )
    with MANIFEST_PATH.open("r", encoding="utf-8") as f:
        rows = list(csv.DictReader(f))
    return rows


def augment_train_image(img: Image.Image) -> list[Image.Image]:
    """
    Augmentasi sederhana HANYA untuk data train setelah split.
    Tidak dipakai untuk val maupun test.
    """
    variants = [img]
    flipped = ImageOps.mirror(img)
    rotated = img.rotate(10, fillcolor=(0, 0, 0))
    bright = ImageEnhance.Brightness(img).enhance(1.1)
    variants.extend([flipped, rotated, bright])
    return variants


def image_to_feature_vector(img: Image.Image) -> np.ndarray:
    """Ekstraksi fitur sederhana (RGB histogram + resized grayscale pixel) untuk SVM/KNN."""
    resized = img.convert("RGB").resize(IMG_SIZE)
    gray_small = np.asarray(resized.convert("L").resize((32, 32)), dtype=np.float32).flatten() / 255.0

    arr = np.asarray(resized, dtype=np.float32)
    hist_bins = []
    for ch in range(3):
        hist, _ = np.histogram(arr[:, :, ch], bins=16, range=(0, 256))
        hist = hist.astype(np.float32) / max(hist.sum(), 1.0)
        hist_bins.append(hist)
    hist_vec = np.concatenate(hist_bins)
    return np.concatenate([gray_small, hist_vec])


def build_split_arrays(rows: list[dict], target_split: str, use_train_aug: bool = False) -> tuple[np.ndarray, np.ndarray, list[str]]:
    X_list = []
    y_list = []
    paths = []

    for row in rows:
        if row["split"] != target_split:
            continue
        label = row["label"]
        if label not in LABEL_TO_IDX:
            continue
        img_path = BASE_DIR / row["file_path"]
        if not img_path.exists():
            continue

        with Image.open(img_path) as im:
            base_img = im.convert("RGB")

        imgs = augment_train_image(base_img) if (target_split == "train" and use_train_aug) else [base_img]
        for idx_aug, variant in enumerate(imgs):
            X_list.append(image_to_feature_vector(variant))
            y_list.append(LABEL_TO_IDX[label])
            paths.append(f"{row['file_path']}#aug{idx_aug}" if use_train_aug and target_split == "train" else row["file_path"])

    if not X_list:
        return np.empty((0, 1072), dtype=np.float32), np.empty((0,), dtype=np.int64), []
    return np.vstack(X_list), np.array(y_list, dtype=np.int64), paths


def evaluate_predictions(y_true: np.ndarray, y_pred: np.ndarray, infer_time_sec: float, sample_paths: list[str]) -> dict:
    n_samples = len(y_true)
    cm = confusion_matrix(y_true, y_pred, labels=[0, 1, 2]).tolist()
    report_dict = classification_report(
        y_true,
        y_pred,
        labels=[0, 1, 2],
        target_names=CLASSES,
        output_dict=True,
        zero_division=0,
    )

    mistakes = []
    for pth, yt, yp in zip(sample_paths, y_true, y_pred):
        if int(yt) != int(yp):
            mistakes.append(
                {
                    "file": pth,
                    "true_label": IDX_TO_LABEL[int(yt)],
                    "pred_label": IDX_TO_LABEL[int(yp)],
                }
            )

    return {
        "num_samples": int(n_samples),
        "accuracy": float(accuracy_score(y_true, y_pred)),
        "macro_f1": float(f1_score(y_true, y_pred, average="macro", zero_division=0)),
        "precision_macro": float(precision_score(y_true, y_pred, average="macro", zero_division=0)),
        "recall_macro": float(recall_score(y_true, y_pred, average="macro", zero_division=0)),
        "confusion_matrix": cm,
        "per_class": {
            cls: {
                "precision": float(report_dict[cls]["precision"]),
                "recall": float(report_dict[cls]["recall"]),
                "f1": float(report_dict[cls]["f1-score"]),
                "support": int(report_dict[cls]["support"]),
            }
            for cls in CLASSES
        },
        "total_inference_sec": float(infer_time_sec),
        "avg_ms_per_sample": float((infer_time_sec / max(n_samples, 1)) * 1000.0),
        "sample_mistakes": mistakes[:10],
    }


def run_classical_baselines(rows: list[dict]) -> dict:
    """Melatih & mengevaluasi SVM dan KNN pada split yang sama."""
    X_train, y_train, _ = build_split_arrays(rows, "train", use_train_aug=True)
    X_test, y_test, test_paths = build_split_arrays(rows, "test", use_train_aug=False)

    results = {}
    if len(X_train) == 0 or len(set(y_train)) < 2:
        print("[INFO] Data train belum cukup untuk melatih SVM/KNN.")
        return {"status": "skipped_insufficient_train_data"}

    svm_model = make_pipeline(StandardScaler(), SVC(kernel="rbf", probability=True, random_state=42))
    svm_model.fit(X_train, y_train)

    knn_model = make_pipeline(StandardScaler(), KNeighborsClassifier(n_neighbors=min(3, len(X_train))))
    knn_model.fit(X_train, y_train)

    import joblib

    joblib.dump(svm_model, CHECKPOINTS_DIR / "baseline_svm.pkl")
    joblib.dump(knn_model, CHECKPOINTS_DIR / "baseline_knn.pkl")

    if len(X_test) > 0:
        t0 = time.perf_counter()
        svm_pred = svm_model.predict(X_test)
        t_svm = time.perf_counter() - t0
        results["svm_test"] = evaluate_predictions(y_test, svm_pred, t_svm, test_paths)

        t0 = time.perf_counter()
        knn_pred = knn_model.predict(X_test)
        t_knn = time.perf_counter() - t0
        results["knn_test"] = evaluate_predictions(y_test, knn_pred, t_knn, test_paths)
    else:
        print("[INFO] Test set masih kosong; model SVM/KNN tersimpan, evaluasi test belum bisa dihitung.")
        results["test_status"] = "empty_test_set"

    return results


if HAS_TORCH:
    class CardDataset(Dataset):
        def __init__(self, rows: list[dict], split_name: str, transform_fn, aug_train: bool = False):
            self.items = []
            for r in rows:
                if r["split"] == split_name and r["label"] in LABEL_TO_IDX:
                    pth = BASE_DIR / r["file_path"]
                    if pth.exists():
                        self.items.append((pth, LABEL_TO_IDX[r["label"]], r["file_path"]))
            self.transform_fn = transform_fn
            self.aug_train = aug_train

        def __len__(self) -> int:
            return len(self.items) * (4 if (self.aug_train and len(self.items) > 0) else 1)

        def __getitem__(self, idx: int):
            base_len = len(self.items)
            item_idx = idx % base_len
            aug_idx = idx // base_len
            pth, label_idx, rel_path = self.items[item_idx]
            with Image.open(pth) as im:
                img = im.convert("RGB")
            if self.aug_train and aug_idx > 0:
                variants = augment_train_image(img)
                img = variants[aug_idx % len(variants)]
            tensor = self.transform_fn(img)
            return tensor, label_idx, rel_path


def run_cnn_experiment(rows: list[dict], freeze_backbone: bool, epochs: int = 5, run_tag: str = "cnn_frozen") -> dict:
    """Melatih model transfer learning (MobileNetV2 jika bobot tersedia/fallback aman) dan menyimpan checkpoint."""
    if not HAS_TORCH:
        return {"status": "torch_not_installed", "note": "Install torch & torchvision untuk melatih CNN."}

    train_tf = transforms.Compose([
        transforms.Resize(IMG_SIZE),
        transforms.ToTensor(),
        transforms.Normalize(mean=[0.485, 0.456, 0.406], std=[0.229, 0.224, 0.225]),
    ])
    eval_tf = train_tf

    train_ds = CardDataset(rows, "train", train_tf, aug_train=True)
    test_ds = CardDataset(rows, "test", eval_tf, aug_train=False)

    if len(train_ds) == 0:
        return {"status": "empty_train_set"}

    train_loader = DataLoader(train_ds, batch_size=min(8, len(train_ds)), shuffle=True)
    device = torch.device("cuda" if torch.cuda.is_available() else "cpu")

    # Coba weights pretrained jika diizinkan/tersedia; bila offline/gagal unduh, pakai weights=None
    try:
        weights = models.MobileNet_V2_Weights.DEFAULT if freeze_backbone else None
        model = models.mobilenet_v2(weights=weights)
    except Exception as exc:
        print(f"[INFO] Fallback ke MobileNetV2 tanpa bobot unduhan ({exc})")
        model = models.mobilenet_v2(weights=None)

    for param in model.features.parameters():
        param.requires_grad = not freeze_backbone

    in_features = model.classifier[1].in_features
    model.classifier[1] = nn.Linear(in_features, len(CLASSES))
    model.to(device)

    criterion = nn.CrossEntropyLoss()
    trainable_params = [p for p in model.parameters() if p.requires_grad]
    optimizer = torch.optim.Adam(trainable_params, lr=1e-3 if freeze_backbone else 3e-4)

    model.train()
    for _ in range(epochs):
        for x_batch, y_batch, _ in train_loader:
            x_batch = x_batch.to(device)
            y_batch = torch.tensor(y_batch, dtype=torch.long, device=device) if not isinstance(y_batch, torch.Tensor) else y_batch.to(device)
            optimizer.zero_grad()
            logits = model(x_batch)
            loss = criterion(logits, y_batch)
            loss.backward()
            optimizer.step()

    ckpt_path = CHECKPOINTS_DIR / f"{run_tag}.pt"
    torch.save(
        {
            "model_arch": "mobilenet_v2",
            "freeze_backbone": freeze_backbone,
            "img_size": IMG_SIZE,
            "classes": CLASSES,
            "state_dict": model.state_dict(),
        },
        ckpt_path,
    )

    out = {"checkpoint": str(ckpt_path.relative_to(BASE_DIR)), "freeze_backbone": freeze_backbone, "epochs": epochs}

    if len(test_ds) > 0:
        test_loader = DataLoader(test_ds, batch_size=min(8, len(test_ds)), shuffle=False)
        model.eval()
        y_true_all, y_pred_all, path_all = [], [], []
        t0 = time.perf_counter()
        with torch.no_grad():
            for x_batch, y_batch, pths in test_loader:
                x_batch = x_batch.to(device)
                logits = model(x_batch)
                preds = torch.argmax(logits, dim=1).cpu().numpy()
                y_true_all.extend(y_batch.numpy() if isinstance(y_batch, torch.Tensor) else y_batch)
                y_pred_all.extend(preds)
                path_all.extend(pths)
        elapsed = time.perf_counter() - t0
        out["test_eval"] = evaluate_predictions(np.array(y_true_all), np.array(y_pred_all), elapsed, path_all)
    else:
        out["test_eval"] = "empty_test_set"

    return out


def main() -> None:
    CHECKPOINTS_DIR.mkdir(parents=True, exist_ok=True)
    rows = load_manifest()
    if not rows:
        print("[INFO] manifest.csv kosong. Tambahkan gambar di data/raw/<bibit|surat|figur> dulu.")
        return

    test_count = sum(1 for r in rows if r["split"] == "test")
    print(f"Membaca {len(rows)} baris dari manifest.csv (jumlah baris test: {test_count}).")
    if test_count < 30:
        print(
            "[PERINGATAN] Jumlah sampel test masih < 30. Metrik test yang muncul saat ini masih sementara "
            "dan belum memenuhi syarat minimal 30 sampel independen (10 per kelas)."
        )

    classical_res = run_classical_baselines(rows)

    cnn_res = {}
    if HAS_TORCH:
        # Eksperimen terkontrol sederhana: frozen vs unfreeze/fine-tune
        cnn_res["exp1_frozen"] = run_cnn_experiment(rows, freeze_backbone=True, epochs=5, run_tag="cnn_frozen")
        cnn_res["exp2_fine_tune"] = run_cnn_experiment(rows, freeze_backbone=False, epochs=5, run_tag="cnn_finetune")
    else:
        print("[INFO] PyTorch belum terpasang; bagian CNN dilewati sementara.")

    report = {
        "classes": CLASSES,
        "img_size": list(IMG_SIZE),
        "classical_baselines": classical_res,
        "cnn_experiments": cnn_res,
    }
    report_path = CHECKPOINTS_DIR / "evaluation_report.json"
    report_path.write_text(json.dumps(report, indent=2), encoding="utf-8")
    print(f"Laporan evaluasi tersimpan di: {report_path}")


if __name__ == "__main__":
    main()