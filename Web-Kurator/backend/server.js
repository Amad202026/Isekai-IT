import express from "express";
import cors from "cors";
import dotenv from "dotenv";
import { ethers } from "ethers";

dotenv.config();
const app = express();
app.use(cors());
app.use(express.json());

const RPC_URL = process.env.RPC_URL || "http://127.0.0.1:8545";
const CONTRACT_ADDRESS = process.env.CONTRACT_ADDRESS || "0x0000000000000000000000000000000000000000";
const ABI = [
  "function balanceOfBatch(address[] accounts, uint256[] ids) view returns (uint256[])"
];

const provider = new ethers.JsonRpcProvider(RPC_URL);
const contract = new ethers.Contract(CONTRACT_ADDRESS, ABI, provider);

// Endpoint baku: GET /inventory?player=0x...
app.get("/inventory", async (req, res) => {
  const player = req.query.player;
  if (!player || !ethers.isAddress(player)) {
    return res.status(400).json({ error: "Parameter ?player= harus berupa alamat wallet yang valid." });
  }

  try {
    const balances = await contract.balanceOfBatch([player, player, player], [1, 2, 3]);
    const bibit = Number(balances[0]);
    const surat = Number(balances[1]);
    const figur = Number(balances[2]);

    res.json({
      player: ethers.getAddress(player),
      inventory: {
        bibit,
        surat,
        figur
      },
      all_tokens_verified: bibit >= 1 && surat >= 1 && figur >= 1
    });
  } catch (err) {
    res.status(502).json({
      error: "Gagal membaca saldo dari smart contract.",
      details: err.message
    });
  }
});

const PORT = process.env.PORT || 3001;
app.listen(PORT, "0.0.0.0", () => console.log(`Inventory API berjalan di http://localhost:${PORT}`));