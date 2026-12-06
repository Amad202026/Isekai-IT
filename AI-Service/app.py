import io
import json
import time
import uuid
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image

from llm_catalog import generate_catalog_reply

try:
    from flask import Flask, jsonify, request

    HAS_FLASK = True
except ImportError:
    HAS_FLASK = False

try:
    import torch
    import torch.nn as nn
    from torchvision import models, transforms

    HAS_TORCH = True
except ImportError:
    HAS_TORCH = False

BASE_DIR = Path(__file__).resolve().parent
CHECKPOINTS_DIR = BASE_DIR / "checkpoints"
PENDING_STORE_PATH = CHECKPOINTS_DIR / "pending_queue.json"
DEFAULT_FALLBACK_WALLET = "0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266"

LABEL_TO_TOKEN = {
    "bibit": 1,
    "surat": 2,
    "figur": 3,
}
TOKEN_TO_LABEL = {v: k for k, v in LABEL_TO_TOKEN.items()}
LABEL_TO_CARD_IMAGE = {
    "bibit": "/assets/cards/bibit.png",
    "surat": "/assets/cards/surat.png",
    "figur": "/assets/cards/figur.png",
}
MISSION_NAMES = {
    1: "Hutan",
    2: "Kedinasan",
    3: "Gacha",
}


def normalize_wallet(raw_wallet: Any) -> str:
    w = str(raw_wallet or "").strip()
    if w.startswith("0x") and len(w) == 42:
        return w
    return DEFAULT_FALLBACK_WALLET


def normalize_entry_for_frontend(entry: dict[str, Any]) -> dict[str, Any]:
    """Menyamakan struktur item agar cocok dibaca oleh main.js (frontend D)."""
    ai_rep = entry.get("ai_report") if isinstance(entry.get("ai_report"), dict) else {}
    label = str(entry.get("predicted_label") or ai_rep.get("predicted_label") or "bibit").lower()
    if label not in LABEL_TO_TOKEN:
        label = "bibit"

    wallet = normalize_wallet(entry.get("player_address") or entry.get("player_wallet"))
    confidence = float(entry.get("confidence") if entry.get("confidence") is not None else ai_rep.get("confidence", 0.9))
    model_version = str(entry.get("model_version") or ai_rep.get("model_version") or "cnn-v1.0")
    ipfs_uri = entry.get("ipfs_uri") or LABEL_TO_CARD_IMAGE.get(label, "/assets/cards/bibit.png")

    normalized = dict(entry)
    normalized["player_wallet"] = wallet
    normalized["player_address"] = wallet
    normalized["predicted_label"] = label
    normalized["confidence"] = confidence
    normalized["model_version"] = model_version
    normalized["ipfs_uri"] = ipfs_uri
    normalized["expected_sha256"] = entry.get("expected_sha256", None)
    normalized["status"] = entry.get("status", "pending")
    normalized["final_category"] = entry.get("final_category", None)
    return normalized


def load_pending_queue() -> list[dict[str, Any]]:
    if not PENDING_STORE_PATH.exists():
        return []
    try:
        data = json.loads(PENDING_STORE_PATH.read_text(encoding="utf-8"))
        if not isinstance(data, list):
            return []
        return [normalize_entry_for_frontend(item) for item in data if isinstance(item, dict)]
    except Exception:
        return []


def save_pending_queue(items: list[dict[str, Any]]) -> None:
    CHECKPOINTS_DIR.mkdir(parents=True, exist_ok=True)
    PENDING_STORE_PATH.write_text(json.dumps(items, indent=2, ensure_ascii=False), encoding="utf-8")


def load_cnn_checkpoint() -> tuple[Any, list[str], tuple[int, int], str]:
    """Memuat checkpoint CNN jika tersedia di folder checkpoints/."""
    classes = ["bibit", "surat", "figur"]
    img_size = (128, 128)
    if not HAS_TORCH:
        return None, classes, img_size, "torch_not_installed"

    for ckpt_name in ("cnn_finetune.pt", "cnn_frozen.pt"):
        ckpt_path = CHECKPOINTS_DIR / ckpt_name
        if ckpt_path.exists():
            try:
                bundle = torch.load(ckpt_path, map_location="cpu")
                ckpt_classes = bundle.get("classes", classes)
                ckpt_size = tuple(bundle.get("img_size", img_size))
                model = models.mobilenet_v2(weights=None)
                in_features = model.classifier[1].in_features
                model.classifier[1] = nn.Linear(in_features, len(ckpt_classes))
                model.load_state_dict(bundle["state_dict"])
                model.eval()
                return model, ckpt_classes, ckpt_size, f"checkpoint:{ckpt_name}"
            except Exception as exc:
                return None, classes, img_size, f"checkpoint_load_error:{exc}"

    return None, classes, img_size, "no_checkpoint_found"


def predict_card_image(image_bytes: bytes) -> dict[str, Any]:
    """Menjalankan inferensi gambar kartu dan mengembalikan format prediksi standar tim."""
    t0 = time.perf_counter()
    with Image.open(io.BytesIO(image_bytes)) as im:
        rgb_img = im.convert("RGB")

    model, classes, img_size, model_version = load_cnn_checkpoint()

    if model is not None and HAS_TORCH:
        tf = transforms.Compose([
            transforms.Resize(img_size),
            transforms.ToTensor(),
            transforms.Normalize(mean=[0.485, 0.456, 0.406], std=[0.229, 0.224, 0.225]),
        ])
        tensor = tf(rgb_img).unsqueeze(0)
        with torch.no_grad():
            logits = model(tensor)
            probs = torch.softmax(logits, dim=1).squeeze(0).cpu().numpy()
        best_idx = int(np.argmax(probs))
        predicted_label = classes[best_idx]
        confidence = float(probs[best_idx])
        elapsed_ms = (time.perf_counter() - t0) * 1000.0
        return {
            "model": "cnn",
            "predicted_label": predicted_label,
            "confidence": round(confidence, 4),
            "model_version": model_version,
            "inference_ms": round(elapsed_ms, 2),
        }

    arr = np.asarray(rgb_img.resize((64, 64)), dtype=np.float32)
    mean_rgb = arr.mean(axis=(0, 1))
    r_val, g_val, b_val = float(mean_rgb[0]), float(mean_rgb[1]), float(mean_rgb[2])

    if g_val > r_val and g_val > b_val:
        predicted_label = "bibit"
    elif b_val > r_val and b_val >= g_val:
        predicted_label = "figur"
    else:
        predicted_label = "surat"

    elapsed_ms = (time.perf_counter() - t0) * 1000.0
    return {
        "model": "cnn_fallback_color_heuristic",
        "predicted_label": predicted_label,
        "confidence": 0.34,
        "model_version": f"{model_version}_untrained_fallback",
        "inference_ms": round(elapsed_ms, 2),
    }


def enqueue_pending_submission(payload: dict[str, Any], prediction: dict[str, Any]) -> dict[str, Any]:
    """Menyimpan pengajuan ke antrean pending untuk diperiksa kurator manusia."""
    label = prediction["predicted_label"]
    token_id = LABEL_TO_TOKEN.get(label, 1)
    mission_id = int(payload.get("mission_id", 1))
    wallet = normalize_wallet(payload.get("player_wallet"))

    entry = normalize_entry_for_frontend({
        "submission_id": f"SUB-{uuid.uuid4().hex[:8].upper()}",
        "player_wallet": wallet,
        "player_address": wallet,
        "mission_id": mission_id,
        "mission_name": MISSION_NAMES.get(mission_id, "Unknown"),
        "token_id": token_id,
        "predicted_label": label,
        "confidence": prediction["confidence"],
        "model_version": prediction["model_version"],
        "ipfs_uri": LABEL_TO_CARD_IMAGE.get(label, "/assets/cards/bibit.png"),
        "expected_sha256": None,
        "status": "pending",
        "review_status": "pending",
        "final_category": None,
        "ai_report": {
            "model": prediction["model"],
            "predicted_label": label,
            "confidence": prediction["confidence"],
            "model_version": prediction["model_version"],
            "inference_ms": prediction["inference_ms"],
            "note": "Prediksi AI hanya saran; wajib diperiksa kurator sebelum IPFS dan mint ERC-1155.",
        },
        "created_at_unix": int(time.time()),
    })

    queue = load_pending_queue()
    queue.append(entry)
    save_pending_queue(queue)
    return entry


def create_app() -> Any:
    if not HAS_FLASK:
        raise RuntimeError("Flask belum terpasang. Pasang dengan: pip install flask")

    app = Flask(__name__)

    @app.after_request
    def add_cors_headers(response):
        response.headers["Access-Control-Allow-Origin"] = "*"
        response.headers["Access-Control-Allow-Headers"] = "Content-Type, Authorization"
        response.headers["Access-Control-Allow-Methods"] = "GET, POST, PATCH, PUT, DELETE, OPTIONS"
        return response

    @app.route("/<path:path>", methods=["OPTIONS"])
    @app.route("/", methods=["OPTIONS"])
    def handle_options(path=""):
        return ("", 204)

    @app.get("/health")
    def health():
        return jsonify({"status": "ok", "service": "isekai_it_ai"}), 200

    @app.post("/predict")
    def api_predict():
        try:
            image_bytes = b""
            if "file" in request.files:
                up = request.files["file"]
                if not up.filename:
                    return jsonify({"error": "Nama file kosong atau file rusak."}), 400
                image_bytes = up.read()
            elif request.is_json and request.get_json(silent=True):
                body = request.get_json(silent=True) or {}
                raw_bytes = body.get("image_bytes")
                if isinstance(raw_bytes, list):
                    image_bytes = bytes(raw_bytes)

            if not image_bytes:
                return jsonify({"error": "Berkas gambar tidak ditemukan atau rusak."}), 400

            prediction = predict_card_image(image_bytes)
            player_wallet = request.form.get("player_wallet") or (
                request.get_json(silent=True) or {}
            ).get("player_wallet", "")
            mission_raw = request.form.get("mission_id") or (
                request.get_json(silent=True) or {}
            ).get("mission_id", 1)
            mission_id = int(mission_raw) if str(mission_raw).isdigit() else 1

            pending_item = enqueue_pending_submission(
                {"player_wallet": player_wallet, "mission_id": mission_id},
                prediction,
            )

            return (
                jsonify(
                    {
                        "model": prediction["model"],
                        "predicted_label": prediction["predicted_label"],
                        "confidence": prediction["confidence"],
                        "model_version": prediction["model_version"],
                        "token_id": LABEL_TO_TOKEN[prediction["predicted_label"]],
                        "status": "pending",
                        "submission_id": pending_item["submission_id"],
                        "ai_report": pending_item["ai_report"],
                    }
                ),
                200,
            )
        except Exception as exc:
            return jsonify({"status": "failed", "error": f"Gagal memproses gambar: {exc}"}), 400

    @app.post("/chat")
    def api_chat():
        data = request.get_json(silent=True) or {}
        message = str(data.get("message", ""))
        history = data.get("history") if isinstance(data.get("history"), list) else []
        unlocked_facts = data.get("unlocked_facts") if isinstance(data.get("unlocked_facts"), list) else []

        result = generate_catalog_reply(message=message, history=history, unlocked_facts=unlocked_facts)
        return jsonify(result), 200

    @app.post("/result")
    def api_result():
        data = request.get_json(silent=True) or {}
        mission_id = int(data.get("mission_id", 1))
        player_wallet = str(data.get("player_wallet", "")).strip()
        predicted_label = str(data.get("predicted_label", "bibit")).strip().lower()
        if predicted_label not in LABEL_TO_TOKEN:
            predicted_label = "bibit"

        confidence = float(data.get("confidence", 0.0))
        model_version = str(data.get("model_version", "unknown"))

        prediction = {
            "model": str(data.get("model", "cnn")),
            "predicted_label": predicted_label,
            "confidence": confidence,
            "model_version": model_version,
            "inference_ms": float(data.get("inference_ms", 0.0)),
        }
        entry = enqueue_pending_submission(
            {"player_wallet": player_wallet, "mission_id": mission_id},
            prediction,
        )
        return jsonify({"status": "pending", "item": entry}), 201

    @app.get("/pending")
    def api_pending():
        queue = load_pending_queue()
        return jsonify(queue), 200

    @app.post("/pin")
    def api_pin():
        data = request.get_json(silent=True) or {}
        sub_id = str(data.get("submission_id", uuid.uuid4().hex[:8]))
        mock_cid = f"QmIsekai{sub_id.replace('-', '')}"
        return jsonify({"cid": mock_cid, "uri": f"ipfs://{mock_cid}"}), 200

    @app.patch("/pending/<submission_id>")
    def api_update_pending(submission_id: str):
        updates = request.get_json(silent=True) or {}
        queue = load_pending_queue()
        updated_item = None
        for item in queue:
            if item.get("submission_id") == submission_id:
                item.update(updates)
                if "status" in updates:
                    item["review_status"] = updates["status"]
                updated_item = item
                break
        if updated_item is None:
            return jsonify({"error": "Submission tidak ditemukan"}), 404
        save_pending_queue(queue)
        return jsonify(updated_item), 200

    return app


if __name__ == "__main__":
    flask_app = create_app()
    flask_app.run(host="127.0.0.1", port=5000, debug=False)