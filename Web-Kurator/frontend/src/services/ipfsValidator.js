import { APP_CONFIG } from "../config/constants.js";

/**
 * Mengonversi URI ipfs://CID menjadi URL gateway HTTP
 */
export function resolveIpfsUrl(uri) {
  if (!uri) return "";
  if (uri.startsWith("ipfs://")) {
    return `${APP_CONFIG.IPFS_GATEWAY}${uri.replace("ipfs://", "")}`;
  }
  return uri;
}

/**
 * Memeriksa apakah media IPFS tersedia dan tidak diganti/rusak.
 * Mengembalikan { valid: boolean, url: string, reason?: string }
 */
export async function validateIpfsMedia(uri, expectedSha256 = null) {
  if (!uri) {
    return { valid: false, url: "", reason: "URI media IPFS kosong atau tidak ditemukan." };
  }

  const resolvedUrl = resolveIpfsUrl(uri);

  try {
    const response = await fetch(resolvedUrl, { cache: "no-store" });
    if (!response.ok) {
      return { valid: false, url: "", reason: `Media IPFS gagal diakses (HTTP ${response.status}).` };
    }

    const contentType = response.headers.get("content-type") || "";
    if (!contentType.startsWith("image/")) {
      return { valid: false, url: "", reason: "Berkas IPFS bukan format gambar yang valid." };
    }

    // Jika sistem menyertakan hash SHA-256 asli, verifikasi bahwa berkas tidak diganti
    if (expectedSha256) {
      const buffer = await response.arrayBuffer();
      const hashBuffer = await crypto.subtle.digest("SHA-256", buffer);
      const hashHex = Array.from(new Uint8Array(hashBuffer))
        .map((b) => b.toString(16).padStart(2, "0"))
        .join("");

      if (hashHex.toLowerCase() !== expectedSha256.toLowerCase()) {
        return {
          valid: false,
          url: "",
          reason: "Peringatan Keamanan: Berkas media IPFS telah diganti atau dimodifikasi!"
        };
      }
    }

    return { valid: true, url: resolvedUrl };
  } catch (err) {
    return { valid: false, url: "", reason: "Media IPFS hilang atau tidak dapat dijangkau jaringan." };
  }
}