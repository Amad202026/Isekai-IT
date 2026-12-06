# Isekai IT — Integrasi Unity RPG, CNN AI, & NFT ERC-1155

Sistem game RPG 3D berbasis **Unity (AnyRPG)** yang terintegrasi dengan **Klasifikasi Kartu CNN (Flask)**, **Portal Kurator Web (Vite + MetaMask)**, dan **Smart Contract ERC-1155 (Hardhat)** untuk memvalidasi progres misi pemain secara *on-chain*.

---

## 1. Arsitektur Layanan & Port

Saat demo berlangsung, **4 layanan lokal** harus berjalan bersamaan di latar belakang sebelum menekan tombol **Play** di Unity:

| Layanan | Folder | Perintah Jalankan | URL / Port |
| :--- | :--- | :--- | :--- |
| **1. Blockchain Node** | `blockchain/` | `npx hardhat node` | `http://127.0.0.1:8545` (Chain ID `31337`) |
| **2. Smart Contract** | `blockchain/` | `npx hardhat run scripts/deploy.js --network localhost` | `0x5FbDB2315678afecb367f032d93F642f64180aa3` |
| **3. Inventory API** | `web-kurator/backend/` | `node server.js` | `http://localhost:3001` |
| **4. AI CNN Server** | `ai-service/` | `python app.py` | `http://127.0.0.1:5000` |
| **5. Web Kurator** | `web-kurator/frontend/` | `npm run dev` | `http://localhost:5173` |

---

## 2. Persiapan Awal (Sekali Saja Sebelum Demo)

### A. Konfigurasi File `.env` Backend
Pastikan file `web-kurator/backend/.env` berisi:
```env
RPC_URL=[http://127.0.0.1:8545](http://127.0.0.1:8545)
CONTRACT_ADDRESS=0x5FbDB2315678afecb367f032d93F642f64180aa3
PORT=3001
```

### B. Pengaturan MetaMask (Browser Kurator)
1. Pilih jaringan **Localhost 8545** (Chain ID `31337`). *(Jika belum muncul, aktifkan **Show test networks** di pengaturan MetaMask).*
2. Gunakan akun deployer/kurator bawaan Hardhat:
   - **Alamat Wallet:** `0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266`
   - **Private Key:** `0xac0974bec39a17e36ba4a6b4d238ff944bacb478cbed5efcae784d7bf4f2ff80`

---

## 3. Urutan Menyalakan Server Saat Demo

Buka **4 jendela PowerShell** secara terpisah dan jalankan perintah berikut secara berurutan:

### Terminal 1 — Node Blockchain Lokal
```powershell
cd blockchain
npx hardhat node
```
*(Biarkan terminal ini tetap menyala di background).*

### Terminal 2 — Deploy Smart Contract & Jalankan Inventory API
```powershell
cd blockchain
npx hardhat run scripts/deploy.js --network localhost

cd ..\web-kurator\backend
node server.js
```
*(Pastikan muncul pesan `Inventory API berjalan di http://localhost:3001`).*

### Terminal 3 — Server AI CNN & Antrean Kurator
```powershell
cd ai-service
python app.py
```
*(Pastikan berjalan di `http://127.0.0.1:5000`).*

### Terminal 4 — Frontend Web Kurator (Meja Goddess)
```powershell
cd web-kurator\frontend
npm run dev
```
Buka **`http://localhost:5173`** di browser, klik **Hubungkan MetaMask**, dan pastikan status jaringan berwarna hijau (**LOCALHOST / HARDHAT**).

---

## 4. Alur Demo End-to-End (Unity ↔ Web ↔ Blockchain)

1. **Input Wallet di Unity:**
   - Jalankan scene **AlamBaka** di Unity.
   - Klik tombol **Isi Alamat** di pojok kanan bawah dan tempel alamat wallet penerima:
     `0xf39Fd6e51aad88F6F4ce6aB8827279cffFb92266`
2. **Dunia 1 (Hutan Karhutla → Token Bibit / ID 1):**
   - Masuk Portal Dunia 1, selesaikan misi, dan ambil kartu **Token Bibit**. Gambar kartu otomatis dikirim ke AI (`/predict`) dan masuk ke antrean web kurator.
   - Di browser (`localhost:5173`), klik **Setujui & Mint Token** pada kartu Bibit → konfirmasi di MetaMask hingga status berubah hijau (**`minted`**).
   - Kembali ke **Alam Baka**, bicara dengan **Goddess** → Unity mengecek saldo on-chain via port `3001` dan membuka **Portal Dunia 2**.
3. **Dunia 2 (Kantor Dinas → Surat Ijin Tambang / ID 2):**
   - Masuk Portal Dunia 2, selesaikan misi wawancara untuk mendapatkan **Token Surat**.
   - Di browser, klik **Setujui & Mint Token** pada kartu Surat → konfirmasi di MetaMask.
   - Kembali ke **Alam Baka**, bicara dengan **Goddess** → **Portal Dunia 3** terbuka.
4. **Dunia 3 (Tambang Emas → Token Figur / ID 3) & Ending:**
   - Masuk Portal Dunia 3, selesaikan misi untuk mendapatkan **Token Figur**.
   - Di browser, klik **Setujui & Mint Token** pada kartu Figur → konfirmasi di MetaMask.
   - Kembali ke **Alam Baka**, bicara dengan **Goddess** → verifikasi ketiga token on-chain sukses dan layar **THE END** muncul.

---

## 5. Troubleshooting Cepat Saat Demo

- **Error `Nonce too high` di MetaMask saat Minting:**
  Setiap kali `npx hardhat node` dimatikan lalu dinyalakan ulang, riwayat transaksi blockchain ter-reset. Buka MetaMask → **Settings** → **Transactions** → klik **Clear activity and nonce data**, lalu refresh halaman web (`F5`).
- **Portal Dunia 2 / 3 Belum Menyala Setelah Minting:**
  Pastikan saldo di tab **Web Inventori Pemain** sudah bertambah menjadi `1` (klik **Cek Saldo**), lalu klik **Goddess** satu kali lagi di Unity untuk memicu pengecekan ulang.