export const APP_CONFIG = {
  USE_MOCK_DATA: false, // Ubah ke false saat endpoint B & C sudah aktif
  API_BASE_URL: import.meta.env.VITE_API_BASE_URL || "http://localhost:8000",
  IPFS_GATEWAY: import.meta.env.VITE_IPFS_GATEWAY || "https://ipfs.io/ipfs/",
  CONTRACT_ADDRESS: import.meta.env.VITE_CONTRACT_ADDRESS || "0x0000000000000000000000000000000000000000",
  
  // Ganti ke "11155111" (Sepolia) saat tahap bukti akhir / deployment testnet
  TARGET_CHAIN_ID: import.meta.env.VITE_TARGET_CHAIN_ID || "31337",
  NETWORK_NAMES: {
    "31337": "Localhost / Hardhat",
    "11155111": "Ethereum Sepolia Testnet"
  }
};

// Standar baku tim (Dilarang diubah sepihak)
export const ITEM_CATALOG = {
  bibit: {
    id: 1,
    label: "bibit",
    name: "Bibit Pohon",
    missionId: 1,
    transferable: true,
    quota: 100,
    localImage: "/assets/cards/bibit.png"
  },
  surat: {
    id: 2,
    label: "surat",
    name: "Surat Ijin Tambang",
    missionId: 2,
    transferable: false, // Surat tidak boleh dipindah ke wallet lain
    quota: 100,
    localImage: "/assets/cards/surat.png"
  },
  figur: {
    id: 3,
    label: "figur",
    name: "Figur",
    missionId: 3,
    transferable: true,
    quota: 100,
    localImage: "/assets/cards/figur.png"
  }
};

export const STATUS = {
  PENDING: "pending",
  APPROVED: "approved",
  REJECTED: "rejected",
  MINTED: "minted",
  FAILED: "failed"
};

// ABI Minimal Fleksibel (Ganti atau timpa dengan contractABI.json dari Anggota C)
export const DEFAULT_ERC1155_ABI = [
  "function mint(address to, uint256 id, uint256 amount, bytes data) external",
  "function balanceOf(address account, uint256 id) view returns (uint256)",
  "function balanceOfBatch(address[] accounts, uint256[] ids) view returns (uint256[])",
  "function safeTransferFrom(address from, address to, uint256 id, uint256 amount, bytes data) external"
];