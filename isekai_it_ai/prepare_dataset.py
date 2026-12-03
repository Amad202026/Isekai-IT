import csv
import os
import re
import shutil
from pathlib import Path

from sklearn.model_selection import GroupShuffleSplit

BASE_DIR = Path(__file__).resolve().parent
RAW_DIR = BASE_DIR / "data" / "raw"
PROCESSED_DIR = BASE_DIR / "data" / "processed"
CHECKPOINTS_DIR = BASE_DIR / "checkpoints"

CLASS_TO_TOKEN = {
    "bibit": 1,
    "surat": 2,
    "figur": 3,
}

IMAGE_EXTENSIONS = {".png", ".jpg", ".jpeg", ".webp"}


def init_folders() -> None:
    """Membuat struktur direktori awal untuk dataset dan checkpoint."""
    for label in CLASS_TO_TOKEN:
        (RAW_DIR / label).mkdir(parents=True, exist_ok=True)
        for split in ("train", "val", "test"):
            (PROCESSED_DIR / split / label).mkdir(parents=True, exist_ok=True)
    CHECKPOINTS_DIR.mkdir(parents=True, exist_ok=True)


def infer_group_id(file_path: Path, label: str) -> str:
    """
    Menentukan group_id dari nama file jika berformat '<group>__<nama>.ext',
    atau memakai prefix sebelum underscore/tanda hubung pertama sebagai fallback.
    Semua gambar dengan group_id sama akan masuk ke split yang sama (anti-bocor).
    """
    stem = file_path.stem
    if "__" in stem:
        prefix = stem.split("__", 1)[0].strip()
        if prefix:
            return f"{label}_{prefix}"
    cleaned = re.split(r"[-_\s]+", stem.strip())[0]
    return f"{label}_{cleaned or 'default'}"


def collect_samples() -> list[dict]:
    """Mengumpulkan seluruh gambar valid dari data/raw/<label>."""
    samples = []
    idx = 1
    for label, token_id in CLASS_TO_TOKEN.items():
        label_dir = RAW_DIR / label
        files = sorted(
            [p for p in label_dir.iterdir() if p.is_file() and p.suffix.lower() in IMAGE_EXTENSIONS]
        )
        for file_path in files:
            rel_path = file_path.relative_to(BASE_DIR).as_posix()
            group_id = infer_group_id(file_path, label)
            samples.append(
                {
                    "sample_id": f"IMG_{idx:04d}",
                    "file_path": rel_path,
                    "label": label,
                    "token_id": token_id,
                    "group_id": group_id,
                    "split": "unassigned",
                    "is_augmented": "false",
                    "source_desc": "data/raw",
                    "license_status": "[PERLU DICEK]",
                }
            )
            idx += 1
    return samples


def assign_group_splits(samples: list[dict], test_size: float = 0.2, val_size: float = 0.15) -> list[dict]:
    """Membagi data berdasarkan group_id agar tidak ada kebocoran data antar-split."""
    n_samples = len(samples)
    groups = [s["group_id"] for s in samples]
    unique_groups = sorted(set(groups))

    if n_samples < 6 or len(unique_groups) < 3:
        print(
            f"[PERINGATAN] Jumlah sampel ({n_samples}) atau grup unik ({len(unique_groups)}) masih terlalu sedikit "
            "untuk split train/val/test yang aman. Isi dulu gambar di data/raw/<bibit|surat|figur>."
        )
        for s in samples:
            s["split"] = "train"
        return samples

    indices = list(range(n_samples))
    labels = [s["label"] for s in samples]

    # Tahap 1: pisahkan test set berdasarkan grup
    gss_test = GroupShuffleSplit(n_splits=1, test_size=test_size, random_state=42)
    trainval_idx, test_idx = next(gss_test.split(indices, labels, groups))

    trainval_indices = [indices[i] for i in trainval_idx]
    trainval_labels = [labels[i] for i in trainval_idx]
    trainval_groups = [groups[i] for i in trainval_idx]

    # Tahap 2: pisahkan val set dari sisa trainval berdasarkan grup
    rel_val_size = min(max(val_size / max(1.0 - test_size, 0.1), 0.1), 0.5)
    if len(set(trainval_groups)) >= 2:
        gss_val = GroupShuffleSplit(n_splits=1, test_size=rel_val_size, random_state=42)
        tr_rel_idx, va_rel_idx = next(gss_val.split(trainval_indices, trainval_labels, trainval_groups))
        train_set = {trainval_indices[i] for i in tr_rel_idx}
        val_set = {trainval_indices[i] for i in va_rel_idx}
    else:
        train_set = set(trainval_indices)
        val_set = set()

    test_set = {indices[i] for i in test_idx}

    for i, s in enumerate(samples):
        if i in test_set:
            s["split"] = "test"
        elif i in val_set:
            s["split"] = "val"
        else:
            s["split"] = "train"

    return samples


def copy_to_processed_splits(samples: list[dict]) -> None:
    """Menyalin file asli ke folder data/processed/<split>/<label>/."""
    for split in ("train", "val", "test"):
        for label in CLASS_TO_TOKEN:
            target_dir = PROCESSED_DIR / split / label
            for existing in target_dir.iterdir():
                if existing.is_file():
                    existing.unlink()

    for s in samples:
        src = BASE_DIR / s["file_path"]
        dst = PROCESSED_DIR / s["split"] / s["label"] / src.name
        shutil.copy2(src, dst)


def write_manifest(samples: list[dict]) -> Path:
    """Menyimpan manifest.csv ke data/processed/manifest.csv."""
    manifest_path = PROCESSED_DIR / "manifest.csv"
    fieldnames = [
        "sample_id",
        "file_path",
        "label",
        "token_id",
        "group_id",
        "split",
        "is_augmented",
        "source_desc",
        "license_status",
    ]
    with manifest_path.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=fieldnames)
        writer.writeheader()
        writer.writerows(samples)
    return manifest_path


def print_summary(samples: list[dict], manifest_path: Path) -> None:
    """Menampilkan ringkasan jumlah sampel per split & kelas serta cek syarat test >= 30 (10/kelas)."""
    print(f"\nManifest disimpan di: {manifest_path}")
    print(f"Total sampel terdeteksi: {len(samples)}")

    for split in ("train", "val", "test"):
        per_class = {
            lbl: sum(1 for s in samples if s["split"] == split and s["label"] == lbl)
            for lbl in CLASS_TO_TOKEN
        }
        print(f"  - {split:5s}: {per_class} (total: {sum(per_class.values())})")

    test_per_class = {
        lbl: sum(1 for s in samples if s["split"] == "test" and s["label"] == lbl)
        for lbl in CLASS_TO_TOKEN
    }
    total_test = sum(test_per_class.values())
    kurang_kelas = [lbl for lbl, cnt in test_per_class.items() if cnt < 10]

    if total_test < 30 or kurang_kelas:
        print(
            f"[CATATAN ATURAN AI] Test set saat ini {total_test} sampel ({test_per_class}). "
            "Syarat minimal: >= 30 sampel independen (minimal 10 per kelas) sebelum evaluasi final."
        )
    else:
        print("[OK] Syarat minimal test set (>= 30 sampel & >= 10 per kelas) sudah terpenuhi.")


def main() -> None:
    init_folders()
    samples = collect_samples()
    if not samples:
        print(
            "Folder data/raw/bibit, surat, dan figur sudah dibuat, tetapi belum ada gambar.\n"
            "Masukkan dulu gambar (termasuk bibit.png, surat.png, figur.png dan gambar tambahan per kelas),\n"
            "lalu jalankan ulang: python prepare_dataset.py"
        )
        return

    samples = assign_group_splits(samples)
    copy_to_processed_splits(samples)
    manifest_path = write_manifest(samples)
    print_summary(samples, manifest_path)


if __name__ == "__main__":
    main()