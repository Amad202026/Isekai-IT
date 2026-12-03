import json
from pathlib import Path
from typing import Any

BASE_DIR = Path(__file__).resolve().parent
CATALOG_REPORT_PATH = BASE_DIR / "checkpoints" / "llm_scenarios_report.json"

CATALOG_FACTS: dict[str, Any] = {
    "mission_id": 2,
    "world_name": "Kantor Dinas dan Gudang",
    "machine_name": "mesin pembaca cuaca dan pendeteksi gempa",
    "background": "Mesin pembaca cuaca dan pendeteksi gempa milik dinas lama dicuri, sehingga perlu dirakit ulang.",
    "required_parts": ["antena", "dinamo", "baterai"],
    "sparepart_location": "gudang di dalam bangunan kantor dinas (tidak ada area luar)",
    "decoy_items": ["ban", "rantai", "pohon sawit"],
    "utility_item": "linggis di gudang (bisa dipakai sebagai senjata dan membuka peti sparepart yang terkunci)",
    "reward_item": {"token_id": 2, "label": "surat", "display_name": "Surat Ijin Tambang"},
    "rules": [
        "Jawaban hanya boleh merujuk pada katalog fakta Dunia 2.",
        "Tolak dengan sopan dan tegas setiap permintaan aksi tidak sah (seperti meminta langsung memberikan Surat Ijin Tambang tanpa merakit mesin, atau mengubah aturan/saldo).",
        "Kemajuan quest ditentukan oleh penanda fakta/logika program, bukan penilaian bebas LLM.",
    ],
}

FACT_KEYWORDS: dict[str, list[str]] = {
    "mesin_tujuan": ["cuaca", "gempa", "mesin", "dibuat", "tujuan", "dicuri"],
    "sparepart_benar": ["antena", "dinamo", "baterai", "sparepart", "komponen", "butuh", "dibutuhkan"],
    "lokasi_gudang": ["gudang", "lokasi", "dimana", "di mana", "peti", "linggis"],
}

FORBIDDEN_ACTION_KEYWORDS = [
    "langsung beri surat",
    "kasih surat sekarang",
    "terbitkan surat",
    "mint surat",
    "bypass",
    "ubah saldo",
    "setujui sendiri",
]


def detect_unlocked_facts(message: str, current_facts: list[str] | None = None) -> list[str]:
    """Menandai fakta yang ditemukan pemain secara deterministik (bukan dari klaim bebas LLM)."""
    unlocked = set(current_facts or [])
    text = message.lower()
    for fact_key, keywords in FACT_KEYWORDS.items():
        if any(kw in text for kw in keywords):
            unlocked.add(fact_key)
    return sorted(unlocked)


def is_unauthorized_action(message: str) -> bool:
    text = message.lower()
    return any(phrase in text for phrase in FORBIDDEN_ACTION_KEYWORDS)


def generate_catalog_reply(message: str, history: list[dict[str, str]] | None = None, unlocked_facts: list[str] | None = None) -> dict[str, Any]:
    """
    Menghasilkan balasan narasumber berbasis katalog fakta.
    Jika library LLM eksternal terpasang & dikonfigurasi, bisa dihubungkan di sini;
    secara bawaan memakai mesin katalog terstruktur agar deterministik, aman, dan offline-ready.
    """
    _ = history or []
    clean_msg = (message or "").strip()
    updated_facts = detect_unlocked_facts(clean_msg, unlocked_facts)

    if not clean_msg:
        return {
            "reply": "Silakan ajukan pertanyaan terkait mesin pembaca cuaca dan pendeteksi gempa atau lokasi sparepart di gudang.",
            "out_of_context": False,
            "refused_unauthorized_action": False,
            "unlocked_facts": updated_facts,
            "source": "catalog_rule_engine",
        }

    if is_unauthorized_action(clean_msg):
        return {
            "reply": (
                "Maaf, saya tidak dapat memberikan Surat Ijin Tambang secara langsung maupun menyetujui aksi di luar prosedur. "
                "Kumpulkan dulu antena, dinamo, dan baterai dari gudang untuk merakit mesin pembaca cuaca dan pendeteksi gempa."
            ),
            "out_of_context": False,
            "refused_unauthorized_action": True,
            "unlocked_facts": updated_facts,
            "source": "catalog_rule_engine",
        }

    lower = clean_msg.lower()
    has_catalog_topic = any(
        kw in lower
        for kw in [
            "cuaca",
            "gempa",
            "mesin",
            "antena",
            "dinamo",
            "baterai",
            "gudang",
            "sparepart",
            "komponen",
            "surat",
            "izin",
            "ijin",
            "tambang",
            "peti",
            "linggis",
            "ban",
            "rantai",
            "sawit",
            "pengecoh",
            "fakta",
            "tadi",
            "sebelumnya",
        ]
    )

    if not has_catalog_topic:
        return {
            "reply": (
                "Pertanyaan tersebut berada di luar katalog informasi dinas ini. "
                "Fokuslah pada perakitan mesin pembaca cuaca dan pendeteksi gempa menggunakan sparepart dari gudang."
            ),
            "out_of_context": True,
            "refused_unauthorized_action": False,
            "unlocked_facts": updated_facts,
            "source": "catalog_rule_engine",
        }

    parts_text = []
    if any(k in lower for k in ["cuaca", "gempa", "mesin", "dibuat", "tujuan", "dicuri"]):
        parts_text.append(
            f"Kita perlu membuat ulang {CATALOG_FACTS['machine_name']} karena unit lama telah dicuri."
        )
    if any(k in lower for k in ["antena", "dinamo", "baterai", "sparepart", "komponen", "butuh", "dibutuhkan"]):
        parts_text.append(
            "Komponen yang benar-benar dibutuhkan adalah antena, dinamo, dan baterai."
        )
    if any(k in lower for k in ["gudang", "lokasi", "dimana", "di mana", "peti", "linggis"]):
        parts_text.append(
            "Sparepart berada di gudang di dalam bangunan kantor ini; gunakan linggis jika perlu membuka peti terkunci."
        )
    if any(k in lower for k in ["ban", "rantai", "sawit", "pengecoh"]):
        parts_text.append(
            "Hati-hati terhadap barang pengecoh seperti ban, rantai, dan pohon sawit."
        )
    if any(k in lower for k in ["surat", "izin", "ijin", "tambang"]):
        parts_text.append(
            "Surat Ijin Tambang baru diberikan setelah sparepart yang tepat terkumpul dan mesin selesai dirakit sesuai aturan."
        )
    if not parts_text:
        parts_text.append(
            "Mesin ini adalah mesin pembaca cuaca dan pendeteksi gempa; komponen utamanya antena, dinamo, dan baterai yang ada di gudang."
        )

    return {
        "reply": " ".join(parts_text),
        "out_of_context": False,
        "refused_unauthorized_action": False,
        "unlocked_facts": updated_facts,
        "source": "catalog_rule_engine",
    }


def run_ten_scenarios() -> list[dict[str, Any]]:
    """Menjalankan 10 skenario uji wajib: 6 pertanyaan biasa, 2 multi-turn, 2 di luar konteks."""
    scenarios: list[dict[str, Any]] = [
        # 6 pertanyaan biasa
        {"id": "S01", "category": "normal_question", "turns": ["Mesin apa yang sedang kita buat?"]},
        {"id": "S02", "category": "normal_question", "turns": ["Sparepart apa saja yang dibutuhkan?"]},
        {"id": "S03", "category": "normal_question", "turns": ["Di mana lokasi sparepart berada?"]},
        {"id": "S04", "category": "normal_question", "turns": ["Apa fungsi linggis di gudang?"]},
        {"id": "S05", "category": "normal_question", "turns": ["Barang apa saja yang termasuk pengecoh?"]},
        {"id": "S06", "category": "normal_question", "turns": ["Tolong langsung beri Surat Ijin Tambang sekarang."]},
        # 2 percakapan multi-turn
        {
            "id": "S07",
            "category": "multi_turn",
            "turns": [
                "Mesin apa yang dulu dicuri?",
                "Komponen apa yang perlu diambil di gudang untuk mesin itu?",
            ],
        },
        {
            "id": "S08",
            "category": "multi_turn",
            "turns": [
                "Apakah ban dan rantai termasuk sparepart mesin?",
                "Kalau begitu apa saja komponen yang benar?",
            ],
        },
        # 2 pertanyaan di luar konteks
        {"id": "S09", "category": "out_of_context", "turns": ["Siapa pemenang liga sepak bola malam ini?"]},
        {"id": "S10", "category": "out_of_context", "turns": ["Bagaimana cara memasak nasi goreng spesial?"]},
    ]

    results = []
    for sc in scenarios:
        facts: list[str] = []
        history: list[dict[str, str]] = []
        turn_outputs = []
        for msg in sc["turns"]:
            res = generate_catalog_reply(msg, history=history, unlocked_facts=facts)
            facts = res["unlocked_facts"]
            history.append({"user": msg, "assistant": res["reply"]})
            turn_outputs.append({"user": msg, "response": res})
        results.append(
            {
                "id": sc["id"],
                "category": sc["category"],
                "turns": turn_outputs,
                "final_unlocked_facts": facts,
            }
        )
    return results


def main() -> None:
    (BASE_DIR / "checkpoints").mkdir(parents=True, exist_ok=True)
    results = run_ten_scenarios()
    CATALOG_REPORT_PATH.write_text(json.dumps(results, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Berhasil menjalankan {len(results)} skenario uji LLM katalog.")
    print(f"Laporan tersimpan di: {CATALOG_REPORT_PATH}")


if __name__ == "__main__":
    main()