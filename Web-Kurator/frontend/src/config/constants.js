export const APP_CONFIG = {
  USE_MOCK_DATA: false,
  API_BASE_URL: "http://localhost:5000",
  IPFS_GATEWAY: import.meta.env.VITE_IPFS_GATEWAY || "https://ipfs.io/ipfs/",
  CONTRACT_ADDRESS: "0x5FbDB2315678afecb367f032d93F642f64180aa3",
  
  TARGET_CHAIN_ID: "31337",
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
    transferable: false,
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

export const DEFAULT_ERC1155_ABI = [
  "function mint(address to, uint256 id, uint256 amount, bytes data) external",
  "function balanceOf(address account, uint256 id) view returns (uint256)",
  "function balanceOfBatch(address[] accounts, uint256[] ids) view returns (uint256[])",
  "function safeTransferFrom(address from, address to, uint256 id, uint256 amount, bytes data) external"
];