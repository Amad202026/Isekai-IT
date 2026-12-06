import { APP_CONFIG, STATUS } from "../config/constants.js";

// Data simulasi agar D dapat menguji seluruh skenario QA sebelum server B/C menyala
let MOCK_QUEUE = [
  {
    submission_id: "SUB-001",
    player_address: "0x70997970C51812dc3A010C7d01b50e0d17dc79C8",
    mission_id: 1,
    predicted_label: "bibit",
    confidence: 0.94,
    model_version: "cnn-v1.0",
    ipfs_uri: "/assets/cards/bibit.png",
    expected_sha256: null,
    status: STATUS.PENDING
  },
  {
    submission_id: "SUB-002",
    player_address: "0x70997970C51812dc3A010C7d01b50e0d17dc79C8",
    mission_id: 2,
    predicted_label: "figur", // Simulasi salah tebak AI -> untuk uji koreksi kurator
    confidence: 0.61,
    model_version: "cnn-v1.0",
    ipfs_uri: "/assets/cards/surat.png",
    expected_sha256: null,
    status: STATUS.PENDING
  },
  {
    submission_id: "SUB-003",
    player_address: "0x70997970C51812dc3A010C7d01b50e0d17dc79C8",
    mission_id: 3,
    predicted_label: "figur",
    confidence: 0.89,
    model_version: "cnn-v1.0",
    ipfs_uri: "https://ipfs.io/ipfs/QmInvalidBrokenHashForTesting", // Simulasi media IPFS hilang
    expected_sha256: null,
    status: STATUS.PENDING
  }
];

export const apiService = {
  async fetchPendingCards() {
    if (APP_CONFIG.USE_MOCK_DATA) {
      return [...MOCK_QUEUE];
    }
    const res = await fetch(`${APP_CONFIG.API_BASE_URL}/pending`);
    if (!res.ok) throw new Error("Gagal mengambil antrean kartu pending dari server AI.");
    return await res.json();
  },

  async pinMetadataToIpfs(payload) {
    if (APP_CONFIG.USE_MOCK_DATA) {
      return { cid: "QmMockMetadataCID12345", uri: "ipfs://QmMockMetadataCID12345" };
    }
    const res = await fetch(`${APP_CONFIG.API_BASE_URL}/pin`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(payload)
    });
    if (!res.ok) throw new Error("Gagal menyematkan metadata final ke IPFS.");
    return await res.json();
  },

  async updateCardStatus(submissionId, updateData) {
    if (APP_CONFIG.USE_MOCK_DATA) {
      MOCK_QUEUE = MOCK_QUEUE.map((item) =>
        item.submission_id === submissionId ? { ...item, ...updateData } : item
      );
      return;
    }
    // Sesuaikan endpoint update status jika Anggota B menyediakan PATCH/POST status
    await fetch(`${APP_CONFIG.API_BASE_URL}/pending/${submissionId}`, {
      method: "PATCH",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(updateData)
    }).catch(() => {});
  }
};