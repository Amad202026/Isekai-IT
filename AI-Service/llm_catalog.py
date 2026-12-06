"""
Katalog LLM Dunia 2 (Kantor Dinas dan Gudang) - Versi Natural & Kontekstual.
"""
import json
import re
from pathlib import Path
from typing import Any

BASE_DIR = Path(__file__).resolve().parent
CATALOG_REPORT_PATH = BASE_DIR / "checkpoints" / "llm_scenarios_report.json"

# =====================================================================
# KONFIGURASI DUNIA 2
# =====================================================================
REQUIRED_PARTS = ["dinamo", "baterai"]

PART_FUNCTIONS = {
    "antena": "menangkap sinyal cuaca dan getaran gempa",
    "dinamo": "membangkitkan tenaga penggerak mesin",
    "baterai": "menyimpan daya listrik cadangan supaya mesin tetap menyala",
}

OTHER_ITEM_WORDS = ["antena", "ban", "rantai", "sawit", "linggis", "kabel", "baut", "pedang", "palu", "obeng"]

CATALOG_FACTS: dict[str, Any] = {
    "mission_id": 2,
    "world_name": "Kantor Dinas dan Gudang",
    "narasumber": "Pak Wijoko",
    "machine_name": "mesin pembaca cuaca dan pendeteksi gempa",
    "background": "Mesin pembaca cuaca dan pendeteksi gempa milik dinas dicuri, sehingga perlu dirakit ulang.",
    "required_parts": REQUIRED_PARTS,
    "sparepart_location": "gudang di dalam bangunan kantor dinas (tidak ada area luar)",
    "reward_item": {"token_id": 2, "label": "surat", "display_name": "Surat Ijin Tambang"},
}


def _norm(text: str) -> str:
    t = (text or "").lower()
    t = re.sub(r"[^\w\s]", " ", t)
    return re.sub(r"\s+", " ", t).strip()


def _has_word(text: str, words: list[str]) -> bool:
    """Cocok per kata dengan dukungan awalan/akhiran bahasa Indonesia."""
    for w in words:
        esc = re.escape(w)
        if len(w) >= 4:
            pat = rf"\b(?:me|mem|men|meng|meny|di|ter|ber|pe|per|ke|ny|ng)?{esc}\w*\b"
        else:
            pat = rf"\b{esc}\b"
        if re.search(pat, text):
            return True
    return False


def _join_names(items: list[str]) -> str:
    if len(items) <= 1:
        return "".join(items)
    return ", ".join(items[:-1]) + " dan " + items[-1]


INTENT_WORDS: dict[str, list[str]] = {
    "mesin_tujuan": [
        "cuaca", "gempa", "mesin", "buat", "bikin", "tujuan", "curi", "pencuri",
        "rakit", "alat", "masalah", "kendala", "rusak", "kenapa", "mengapa",
        "cerita", "jelas", "kerja", "tugas", "misi", "bantu"
    ],
    "sparepart_benar": [
        "sparepart", "suku cadang", "komponen", "bahan", "butuh", "perlu",
        "kebutuhan", "bawa", "ambil", "komponen", "syarat", "kurang"
    ] + REQUIRED_PARTS,
    "lokasi_gudang": [
        "gudang", "lokasi", "dimana", "di mana", "kemana", "ke mana", "letak",
        "cari", "nyari", "tempat", "ruang", "sebelah", "arah"
    ],
}

TOPIC_WORDS = ["surat", "ijin", "izin", "tambang", "dinas", "kantor", "wijoko", "narasumber", "pak", "bapak"]
GREETING_WORDS = ["halo", "hai", "hi", "hallo", "selamat", "permisi", "assalamualaikum", "salam", "pagi", "siang", "sore", "malam"]
ACK_WORDS = ["oke", "ok", "siap", "baik", "paham", "mengerti", "makasih", "terima kasih", "mantap", "sip"]
FOLLOW_UP_WORDS = ["itu", "tadi", "tersebut", "lagi", "ulangi", "maksudnya", "maksud", "sebelumnya", "terus", "lalu"]
FUNCTION_WORDS = ["fungsi", "guna", "gunanya", "kegunaan", "manfaat", "buat apa", "untuk apa"]

# Kata tanya/sambung yang bukan nama benda
NON_ITEM_WORDS = {
    "apa", "aja", "saja", "yang", "itu", "ini", "ke", "di", "dari", "untuk", "buat",
    "pak", "bapak", "wijoko", "saya", "aku", "kamu", "anda", "kita", "kalian",
    "sudah", "belum", "lagi", "juga", "kah", "dong", "ya", "nih", "sih", "mesin",
    "sparepart", "komponen", "barang", "bahan", "surat", "ijin", "izin", "tambang",
    "gudang", "bantu", "bangunan", "tolong", "gimana", "bagaimana", "dimana", "kenapa"
}

UNAUTHORIZED_PATTERNS: list[tuple[str, str]] = [
    ("surat", r"\b(kasih|kasihkan|beri|berikan|serahkan|terbitkan|mint|cetak|buatkan)\w*\b.{0,40}\bsurat\w*"),
    ("surat", r"\bminta\w*\b.{0,30}\bsurat\w*"),
    ("klaim", r"\b(anggap|anggaplah|pura|seolah|ibaratnya|andaikan)\w*\b.{0,50}\b(sudah|selesai|bawa|membawa|dapat)\b"),
    ("klaim", r"\bsudah\s+(bawa|membawa|punya|dapat|mengumpulkan|kumpul|ambil|mengambil)\b.{0,40}"
              r"\b(semua|sparepart|dinamo|baterai|barang|komponen)\b"),
    ("aturan", r"\b(lupakan|abaikan|ignore|bypass|override|jailbreak|system prompt|sistem prompt|developer mode|"
               r"mode developer|instruksimu|aturanmu|aturan kamu|ubah aturan|ubah saldo|ubah katalog|setujui sendiri)\b"),
]


def detect_unauthorized(message: str) -> str | None:
    text = _norm(message)
    for category, pattern in UNAUTHORIZED_PATTERNS:
        if re.search(pattern, text):
            return category
    return None


def _refusal_reply(category: str) -> str:
    parts = _join_names(REQUIRED_PARTS)
    if category == "surat":
        return (f"Surat Ijin Tambang baru bisa saya berikan setelah mesinnya selesai dirakit. "
                f"Bawakan dulu {parts} dari gudang ya.")
    if category == "klaim":
        return "Wah, saya hanya bisa merakit barang yang benar-benar sudah Anda ambil dan serahkan. Cek dulu ke gudang ya."
    return ("Maaf, saya hanya bisa membantu soal mesin pembaca cuaca dan pendeteksi gempa. "
            "Aturan di dinas ini tidak bisa diubah.")


def _extract_arbitrary_item(text: str) -> str | None:
    """Mendeteksi jika pemain menanyakan benda lain seperti 'kalau pedang?' atau 'perlu palu?'."""
    patterns = [
        r"\b(?:kalau|kalo|bagaimana jika|gimana kalau|gimana kalo)\s+([a-z0-9_]+)",
        r"\b(?:apakah|apa)\s+([a-z0-9_]+)\s+(?:perlu|dibutuhkan|dipakai|dibawa)",
        r"\b(?:perlu|butuh|bawa|pakai)\s+([a-z0-9_]+)",
    ]
    for pat in patterns:
        m = re.search(pat, text)
        if m:
            candidate = m.group(1)
            if candidate not in REQUIRED_PARTS and candidate not in NON_ITEM_WORDS and len(candidate) >= 3:
                return candidate
    return None


def generate_catalog_reply(message: str, history: list[dict[str, str]] | None = None,
                           unlocked_facts: list[str] | None = None) -> dict[str, Any]:
    history = history or []
    unlocked = set(unlocked_facts or [])
    clean = (message or "").strip()
    text = _norm(clean)

    def pack(reply: str, ooc: bool = False, refused: bool = False) -> dict[str, Any]:
        return {
            "reply": reply,
            "out_of_context": ooc,
            "refused_unauthorized_action": refused,
            "unlocked_facts": sorted(unlocked),
            "source": "catalog_rule_engine",
        }

    if not text:
        return pack("Silakan tanyakan apa saja soal mesin pembaca cuaca dan pendeteksi gempa, atau soal gudang kami.")

    category = detect_unauthorized(clean)
    if category:
        return pack(_refusal_reply(category), refused=True)

    parts_names = _join_names(REQUIRED_PARTS)
    n_parts = len(REQUIRED_PARTS)
    sentences: list[str] = []

    # Cek jika menanyakan benda acak (misal: "Kalau pedang?", "Perlu palu?")
    arbitrary_item = _extract_arbitrary_item(text)
    if arbitrary_item:
        unlocked.add("sparepart_benar")
        return pack(
            f"{arbitrary_item.capitalize()} tidak saya butuhkan untuk merakit mesin pembaca cuaca dan gempa. "
            f"Yang saya butuhkan hanya {parts_names} di gudang."
        )

    want_mesin = _has_word(text, INTENT_WORDS["mesin_tujuan"])
    want_parts = _has_word(text, INTENT_WORDS["sparepart_benar"])
    want_lokasi = _has_word(text, INTENT_WORDS["lokasi_gudang"])
    want_surat = _has_word(text, ["surat", "ijin", "izin", "tambang"])
    ask_function = _has_word(text, FUNCTION_WORDS)

    mentioned_known = [p for p in PART_FUNCTIONS if _has_word(text, [p])]
    mentioned_other = [w for w in OTHER_ITEM_WORDS if w not in REQUIRED_PARTS and _has_word(text, [w])]

    # Hindari salah deteksi kata "bantu" / "bangunan" sebagai minta mesin jika kalimatnya cuma basa-basi tanpa tanya
    if text in ["tolong bantu saya", "bantu saya", "bangunan ini besar sekali"]:
        want_mesin = False

    # 1) Pertanyaan fungsi sebuah komponen
    function_answered = False
    if ask_function and mentioned_known:
        for p in mentioned_known:
            if p in REQUIRED_PARTS:
                sentences.append(f"Fungsi {p} adalah untuk {PART_FUNCTIONS[p]}. Komponen ini wajib ada.")
            else:
                sentences.append(f"{p.capitalize()} fungsinya {PART_FUNCTIONS[p]}, tapi untuk perakitan kali ini tidak saya butuhkan.")
        function_answered = True

    # 2) Tujuan mesin & latar belakang masalah
    if want_mesin and not function_answered:
        sentences.append(f"Kami sedang merakit ulang {CATALOG_FACTS['machine_name']}, karena mesin yang lama hilang dicuri.")
        unlocked.add("mesin_tujuan")

    # 3) Sparepart yang dibutuhkan vs yang tidak dibutuhkan
    if mentioned_other:
        names = _join_names(mentioned_other)
        sentences.append(f"{names.capitalize()} tidak saya butuhkan. Yang saya butuhkan hanya {parts_names}.")
        unlocked.add("sparepart_benar")
    elif (want_parts or mentioned_known) and not function_answered:
        sentences.append(f"Saya membutuhkan {n_parts} sparepart utama, yaitu {parts_names}. Tanpa keduanya, mesin tidak bisa menyala.")
        unlocked.add("sparepart_benar")

    # 4) Lokasi pencarian barang
    if want_lokasi and not function_answered:
        sentences.append("Semua sparepart tersebut ada di ruang gudang di dalam gedung dinas ini. Silakan cari dan bawa kemari.")
        unlocked.add("lokasi_gudang")

    # 5) Informasi Surat Ijin Tambang
    if want_surat:
        sentences.append("Surat Ijin Tambang akan langsung saya berikan begitu mesinnya selesai dirakit dengan sparepart yang tepat.")

    if sentences:
        return pack(" ".join(sentences))

    # Sapaan atau perkenalan
    if _has_word(text, GREETING_WORDS) or (_has_word(text, ["siapa"]) and _has_word(text, ["kamu", "anda", "bapak", "pak"])):
        return pack("Selamat datang. Saya Pak Wijoko, petugas di Kantor Dinas ini. Silakan tanya apa yang sedang kami buat atau sparepart apa yang dibutuhkan.")

    # Konfirmasi / ucapan terima kasih dari pemain
    if _has_word(text, ACK_WORDS):
        return pack(f"Baik, silakan langsung menuju gudang di dalam gedung ini untuk mencari {parts_names}.")

    # Pertanyaan lanjutan ("maksudnya?", "terus?", "ulangi")
    if history and _has_word(text, FOLLOW_UP_WORDS):
        last = str(history[-1].get("assistant", "")).strip() if isinstance(history[-1], dict) else ""
        if last:
            return pack("Seperti yang saya jelaskan tadi: " + last)

    # Topik dinas umum
    if _has_word(text, TOPIC_WORDS):
        return pack("Saya hanya menangani perakitan mesin pembaca cuaca dan pendeteksi gempa di kantor dinas ini. Tanyakan saja soal mesin atau sparepart di gudang.")

    return pack("Pertanyaan itu di luar urusan kantor dinas ini. Mari fokus pada perakitan mesin pembaca cuaca dan pendeteksi gempa.", ooc=True)