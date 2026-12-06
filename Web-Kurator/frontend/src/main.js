import { ITEM_CATALOG, STATUS } from "./config/constants.js";
import { web3Service } from "./services/web3Service.js";
import { apiService } from "./services/apiService.js";
import { validateIpfsMedia } from "./services/ipfsValidator.js";

const connectBtn = document.getElementById("connectBtn");
const networkBadge = document.getElementById("networkBadge");
const globalAlert = document.getElementById("globalAlert");
const pendingGrid = document.getElementById("pendingGrid");
const inventoryGrid = document.getElementById("inventoryGrid");
const endingStatus = document.getElementById("endingStatus");

let sembunyikanDitolak = false;

function showAlert(msg) {
  if (!msg) {
    globalAlert.style.display = "none";
    return;
  }
  globalAlert.textContent = msg;
  globalAlert.style.display = "block";
}

function updateWalletUI(state) {
  if (!state.connected) {
    connectBtn.textContent = "Hubungkan MetaMask";
    networkBadge.textContent = "Belum Terhubung";
    networkBadge.className = "badge badge-pending";
    showAlert(null);
    return;
  }

  connectBtn.textContent = `${state.account.slice(0, 6)}...${state.account.slice(-4)}`;
  document.getElementById("playerWalletInput").value = state.account;

  if (state.isCorrectNetwork) {
    networkBadge.textContent = state.expectedNetworkName;
    networkBadge.className = "badge badge-minted";
    showAlert(null);
  } else {
    networkBadge.textContent = `Jaringan Salah (Chain ${state.chainId})`;
    networkBadge.className = "badge badge-failed";
    showAlert(`Peringatan: MetaMask berada di jaringan yang salah. Pindahkan ke ${state.expectedNetworkName}.`);
  }
}

connectBtn.addEventListener("click", async () => {
  try {
    const state = await web3Service.connectWallet(updateWalletUI);
    updateWalletUI(state);
  } catch (err) {
    showAlert(err.message);
  }
});

// Navigasi Tab
document.querySelectorAll(".tab-btn").forEach((btn) => {
  btn.addEventListener("click", () => {
    document.querySelectorAll(".tab-btn").forEach((b) => b.classList.remove("active"));
    btn.classList.add("active");
    const target = btn.dataset.tab;
    document.getElementById("tab-review").style.display = target === "review" ? "block" : "none";
    document.getElementById("tab-inventory").style.display = target === "inventory" ? "block" : "none";
  });
});

// Buat wadah bagian bawah & garis pembeda satu kali
function pastikanWadahRiwayat() {
  let wrapper = document.getElementById("historySectionWrapper");
  if (wrapper) return wrapper;

  wrapper = document.createElement("div");
  wrapper.id = "historySectionWrapper";
  wrapper.style.marginTop = "2.25rem";
  wrapper.innerHTML = `
    <hr style="border: 0; border-top: 2px dashed rgba(255, 255, 255, 0.18); margin-bottom: 1.25rem;" />
    <div style="display:flex; justify-content:space-between; align-items:center; flex-wrap:wrap; gap:0.75rem; margin-bottom:1rem;">
      <div>
        <h3 style="margin:0; font-size:1.05rem; color:var(--text-muted);">Arsip Kartu (Sudah Mint & Ditolak)</h3>
        <span style="font-size:0.8rem; color:var(--text-muted);">Kartu yang sudah diproses dipisahkan ke bagian bawah ini.</span>
      </div>
      <button id="toggleRejectedBtn" type="button" style="padding:0.45rem 0.85rem; font-size:0.8rem; border-radius:6px; cursor:pointer;">
        Sembunyikan yang Ditolak
      </button>
    </div>
    <div id="historyGrid" class="${pendingGrid.className}"></div>
  `;

  pendingGrid.parentNode.insertBefore(wrapper, pendingGrid.nextSibling);

  const toggleBtn = wrapper.querySelector("#toggleRejectedBtn");
  toggleBtn.addEventListener("click", () => {
    sembunyikanDitolak = !sembunyikanDitolak;
    toggleBtn.textContent = sembunyikanDitolak ? "Tampilkan yang Ditolak" : "Sembunyikan yang Ditolak";
    renderPendingCards();
  });

  return wrapper;
}

async function buatElemenKartu(item) {
  const mediaCheck = await validateIpfsMedia(item.ipfs_uri, item.expected_sha256);
  const cardEl = document.createElement("div");
  cardEl.className = "card";

  const isLocked = item.status === STATUS.MINTED || item.status === STATUS.REJECTED;
  if (isLocked) {
    cardEl.style.opacity = "0.78";
  }

  const mediaHTML = mediaCheck.valid
    ? `<div class="card-img-box"><img src="${mediaCheck.url}" alt="Kartu Pengajuan" /></div>`
    : `<div class="card-img-box"><div class="ipfs-warning">⚠️ <strong>Media IPFS Bermasalah</strong><br/>${mediaCheck.reason}</div></div>`;

  const selectedCategory = item.final_category || item.predicted_label;

  cardEl.innerHTML = `
    <div style="display:flex; justify-content:space-between; align-items:center;">
      <strong>#${item.submission_id} (Misi ${item.mission_id})</strong>
      <span id="status-${item.submission_id}" class="badge badge-${item.status}">${item.status}</span>
    </div>
    ${mediaHTML}
    <div style="font-size:0.85rem; color:var(--text-muted);">
      <div>Penerima: <code>${item.player_address.slice(0, 8)}...${item.player_address.slice(-6)}</code></div>
      <div>Prediksi AI: <strong>${item.predicted_label}</strong> (${(item.confidence * 100).toFixed(1)}% · ${item.model_version})</div>
    </div>
    <div>
      <label style="font-size:0.8rem;">Kategori Final (Koreksi Kurator):</label>
      <select id="cat-${item.submission_id}" ${isLocked ? "disabled" : ""}>
        <option value="bibit" ${selectedCategory === "bibit" ? "selected" : ""}>1 - Bibit Pohon (bibit)</option>
        <option value="surat" ${selectedCategory === "surat" ? "selected" : ""}>2 - Surat Ijin Tambang (surat)</option>
        <option value="figur" ${selectedCategory === "figur" ? "selected" : ""}>3 - Figur (figur)</option>
      </select>
    </div>
    <div id="msg-${item.submission_id}" style="font-size:0.8rem;"></div>
    <div class="btn-group">
      <button id="approve-${item.submission_id}" class="primary" ${isLocked || !mediaCheck.valid ? "disabled" : ""}>
        Setujui & Mint Token
      </button>
      <button id="reject-${item.submission_id}" class="danger" ${isLocked ? "disabled" : ""}>
        Tolak
      </button>
    </div>
  `;

  // Event Setujui & Mint
  cardEl.querySelector(`#approve-${item.submission_id}`).addEventListener("click", async () => {
    const finalCategory = document.getElementById(`cat-${item.submission_id}`).value;
    const statusBadge = document.getElementById(`status-${item.submission_id}`);
    const msgBox = document.getElementById(`msg-${item.submission_id}`);

    statusBadge.textContent = STATUS.APPROVED;
    statusBadge.className = `badge badge-${STATUS.APPROVED}`;
    msgBox.textContent = "Menyematkan metadata IPFS & menunggu konfirmasi MetaMask...";

    try {
      await apiService.pinMetadataToIpfs({
        submission_id: item.submission_id,
        final_category: finalCategory,
        predicted_label: item.predicted_label,
        curator_status: STATUS.APPROVED
      });

      const mintResult = await web3Service.mintCardToken(item.player_address, finalCategory);

      if (mintResult.success) {
        statusBadge.textContent = STATUS.MINTED;
        statusBadge.className = `badge badge-${STATUS.MINTED}`;
        msgBox.innerHTML = `<span style="color:var(--status-minted);">Berhasil diterbitkan! Tx: ${mintResult.txHash.slice(0, 12)}...</span>`;
        await apiService.updateCardStatus(item.submission_id, {
          final_category: finalCategory,
          status: STATUS.MINTED,
          tx_hash: mintResult.txHash
        });
        await renderPendingCards();
      } else {
        statusBadge.textContent = STATUS.FAILED;
        statusBadge.className = `badge badge-${STATUS.FAILED}`;
        msgBox.innerHTML = `<span style="color:var(--status-failed);">Gagal: ${mintResult.error}</span>`;
        await apiService.updateCardStatus(item.submission_id, {
          final_category: finalCategory,
          status: STATUS.FAILED
        });
      }
    } catch (err) {
      statusBadge.textContent = STATUS.FAILED;
      statusBadge.className = `badge badge-${STATUS.FAILED}`;
      msgBox.innerHTML = `<span style="color:var(--status-failed);">${err.message}</span>`;
    }
  });

  // Event Tolak
  cardEl.querySelector(`#reject-${item.submission_id}`).addEventListener("click", async () => {
    const statusBadge = document.getElementById(`status-${item.submission_id}`);
    statusBadge.textContent = STATUS.REJECTED;
    statusBadge.className = `badge badge-${STATUS.REJECTED}`;
    await apiService.updateCardStatus(item.submission_id, { status: STATUS.REJECTED });
    await renderPendingCards();
  });

  return cardEl;
}

// Render Halaman Review (Meja Goddess)
async function renderPendingCards() {
  const historyWrapper = pastikanWadahRiwayat();
  const historyGrid = document.getElementById("historyGrid");

  pendingGrid.innerHTML = "<p>Memuat pengajuan kartu...</p>";
  historyGrid.innerHTML = "";

  const cards = await apiService.fetchPendingCards();
  // Urutkan pengajuan terbaru di paling atas
  const orderedCards = [...cards].reverse();

  const aktifCards = orderedCards.filter(
    (item) => item.status !== STATUS.REJECTED && item.status !== STATUS.MINTED
  );
  const arsipCards = orderedCards.filter((item) => {
    if (item.status === STATUS.REJECTED) return !sembunyikanDitolak;
    return item.status === STATUS.MINTED;
  });

  pendingGrid.innerHTML = "";
  if (aktifCards.length === 0) {
    pendingGrid.innerHTML = "<p style='color:var(--text-muted);'>Tidak ada pengajuan kartu yang menunggu pemeriksaan.</p>";
  } else {
    for (const item of aktifCards) {
      pendingGrid.appendChild(await buatElemenKartu(item));
    }
  }

  const adaArsipTotal = orderedCards.some(
    (item) => item.status === STATUS.REJECTED || item.status === STATUS.MINTED
  );
  historyWrapper.style.display = adaArsipTotal ? "block" : "none";

  if (arsipCards.length === 0 && adaArsipTotal) {
    historyGrid.innerHTML = "<p style='color:var(--text-muted);'>Kartu yang ditolak sedang disembunyikan.</p>";
  } else {
    for (const item of arsipCards) {
      historyGrid.appendChild(await buatElemenKartu(item));
    }
  }
}

// Render Halaman Web Inventori
document.getElementById("checkInvBtn").addEventListener("click", async () => {
  const wallet = document.getElementById("playerWalletInput").value.trim();
  inventoryGrid.innerHTML = "<p>Membaca saldo dari smart contract...</p>";

  try {
    const data = await web3Service.getPlayerInventory(wallet);
    endingStatus.innerHTML = data.isEndingEligible
      ? `<span class="badge badge-minted">✓ Ketiga Token Sah — Siap Verifikasi Ending di Pagoda</span>`
      : `<span class="badge badge-pending">Belum Lengkap — Selesaikan Misi & Minta Pengesahan Goddess</span>`;

    inventoryGrid.innerHTML = Object.values(ITEM_CATALOG)
      .map((meta) => {
        const count = data.items[meta.label] || 0;
        const transferBadge = meta.transferable
          ? `<span class="badge badge-approved">Boleh Ditransfer</span>`
          : `<span class="badge badge-failed">Tidak Dapat Dipindah</span>`;

        return `
          <div class="card">
            <div style="display:flex; justify-content:space-between;">
              <strong>ID #${meta.id} · ${meta.name}</strong>
              ${transferBadge}
            </div>
            <div class="card-img-box"><img src="${meta.localImage}" alt="${meta.name}" /></div>
            <div style="display:flex; justify-content:space-between; align-items:center;">
              <span>Saldo On-Chain:</span>
              <strong style="font-size:1.25rem; color:var(--accent-gold);">${count}</strong>
            </div>
          </div>
        `;
      })
      .join("");
  } catch (err) {
    inventoryGrid.innerHTML = `<div class="alert-banner">${err.message}</div>`;
  }
});

renderPendingCards();