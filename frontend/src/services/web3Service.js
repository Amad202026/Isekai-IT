import { ethers } from "ethers";
import rawAbi from "../config/contractABI.json";
import { APP_CONFIG, DEFAULT_ERC1155_ABI, ITEM_CATALOG } from "../config/constants.js";

// Mendukung format array ABI langsung maupun objek artefak Hardhat/Foundry { abi: [...] }
const RESOLVED_ABI = Array.isArray(rawAbi)
  ? rawAbi
  : Array.isArray(rawAbi?.abi) && rawAbi.abi.length > 0
  ? rawAbi.abi
  : DEFAULT_ERC1155_ABI;

class Web3Service {
  constructor() {
    this.provider = null;
    this.signer = null;
    this.account = null;
    this.chainId = null;
    this.abi = RESOLVED_ABI;
  }

  isMetaMaskInstalled() {
    return typeof window !== "undefined" && typeof window.ethereum !== "undefined";
  }

  // 1. Menghubungkan MetaMask & memasang listener akun/jaringan
  async connectWallet(onStateChange) {
    if (!this.isMetaMaskInstalled()) {
      throw new Error("MetaMask tidak terdeteksi. Pasang ekstensi MetaMask terlebih dahulu.");
    }

    this.provider = new ethers.BrowserProvider(window.ethereum);
    const accounts = await this.provider.send("eth_requestAccounts", []);
    this.signer = await this.provider.getSigner();
    this.account = ethers.getAddress(accounts[0]);

    const network = await this.provider.getNetwork();
    this.chainId = network.chainId.toString();

    // Bersihkan listener lama agar tidak ganda
    window.ethereum.removeAllListeners?.("accountsChanged");
    window.ethereum.removeAllListeners?.("chainChanged");

    // Deteksi jika kurator mengganti akun di MetaMask
    window.ethereum.on("accountsChanged", async (newAccounts) => {
      if (newAccounts.length === 0) {
        this.account = null;
        this.signer = null;
      } else {
        this.account = ethers.getAddress(newAccounts[0]);
        this.signer = await this.provider.getSigner();
      }
      if (onStateChange) onStateChange(this.getState());
    });

    // Deteksi jika jaringan MetaMask berpindah
    window.ethereum.on("chainChanged", async () => {
      this.provider = new ethers.BrowserProvider(window.ethereum);
      const net = await this.provider.getNetwork();
      this.chainId = net.chainId.toString();
      if (this.account) {
        this.signer = await this.provider.getSigner();
      }
      if (onStateChange) onStateChange(this.getState());
    });

    return this.getState();
  }

  // 2. Fitur bantu pindah jaringan MetaMask otomatis ke TARGET_CHAIN_ID
  async switchToTargetNetwork() {
    if (!this.isMetaMaskInstalled()) return;
    const hexChainId = "0x" + BigInt(APP_CONFIG.TARGET_CHAIN_ID).toString(16);
    await window.ethereum.request({
      method: "wallet_switchEthereumChain",
      params: [{ chainId: hexChainId }]
    });
  }

  getState() {
    return {
      connected: Boolean(this.account),
      account: this.account,
      chainId: this.chainId,
      isCorrectNetwork: this.chainId === APP_CONFIG.TARGET_CHAIN_ID,
      expectedNetworkName:
        APP_CONFIG.NETWORK_NAMES[APP_CONFIG.TARGET_CHAIN_ID] || `Chain ID ${APP_CONFIG.TARGET_CHAIN_ID}`
    };
  }

  // 3. Eksekusi Minting Token oleh Kurator (Meja Goddess)
  async mintCardToken(playerAddress, categoryLabel) {
    const state = this.getState();

    if (!state.connected || !this.signer) {
      return { success: false, status: "failed", error: "Wallet kurator belum terhubung." };
    }
    if (!state.isCorrectNetwork) {
      return {
        success: false,
        status: "failed",
        error: `Jaringan salah! Pindahkan MetaMask ke ${state.expectedNetworkName}.`
      };
    }

    const item = ITEM_CATALOG[categoryLabel];
    if (!item) {
      return { success: false, status: "failed", error: `Kategori item tidak dikenali: ${categoryLabel}` };
    }
    if (!ethers.isAddress(playerAddress)) {
      return { success: false, status: "failed", error: "Alamat wallet penerima tidak valid." };
    }

    try {
      const contract = new ethers.Contract(APP_CONFIG.CONTRACT_ADDRESS, this.abi, this.signer);

      // Panggil fungsi mint sesuai ABI kontrak Anggota C
      // Catatan: Jika di kontrak C nama fungsinya misal 'mintItem(to, id, amount)', sesuaikan baris ini
      const tx = await contract.mint(playerAddress, item.id, 1, "0x");
      
      // Menunggu konfirmasi blok dari jaringan
      const receipt = await tx.wait();

      if (receipt && receipt.status === 1) {
        return {
          success: true,
          status: "minted",
          txHash: receipt.hash,
          gasUsed: receipt.gasUsed ? receipt.gasUsed.toString() : "0"
        };
      }
      return { success: false, status: "failed", error: "Transaksi gagal dieksekusi di blockchain." };
    } catch (err) {
      // Penanganan error terperinci Ethers.js v6
      let errorMessage = "Transaksi gagal atau ditolak smart contract.";

      if (err.code === "ACTION_REJECTED" || err.code === 4001) {
        errorMessage = "Transaksi ditolak oleh pengguna di MetaMask.";
      } else if (err.reason) {
        // Menangkap pesan revert Solidity (misal: "Caller is not curator" atau "Quota exceeded")
        errorMessage = `Kontrak Menolak (Revert): ${err.reason}`;
      } else if (err.shortMessage) {
        errorMessage = `Gagal: ${err.shortMessage}`;
      }

      return { success: false, status: "failed", error: errorMessage };
    }
  }

  // 4. Pembacaan Saldo Token On-Chain (Web Inventori)
  async getPlayerInventory(playerAddress) {
    if (!ethers.isAddress(playerAddress)) {
      throw new Error("Format alamat wallet pemain tidak valid.");
    }

    // Gunakan provider MetaMask jika ada, atau fallback ke RPC baca-saja
    const runner = this.provider || new ethers.BrowserProvider(window.ethereum);
    const contract = new ethers.Contract(APP_CONFIG.CONTRACT_ADDRESS, this.abi, runner);

    // Membaca saldo ID 1 (bibit), 2 (surat), 3 (figur) sekaligus
    const balances = await contract.balanceOfBatch(
      [playerAddress, playerAddress, playerAddress],
      [1, 2, 3]
    );

    // Konversi BigInt Ethers v6 menjadi Number standar
    const bibit = Number(balances[0]);
    const surat = Number(balances[1]);
    const figur = Number(balances[2]);

    return {
      player: ethers.getAddress(playerAddress),
      items: { bibit, surat, figur },
      isEndingEligible: bibit >= 1 && surat >= 1 && figur >= 1
    };
  }
}

export const web3Service = new Web3Service();