using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace IsekaiIT.World2
{
    // ====== Bentuk data (nama field HARUS sama dengan JSON dari server Python B) ======

    [Serializable]
    public class ChatTurn
    {
        public string user;
        public string assistant;
    }

    [Serializable]
    public class ChatRequest
    {
        public string message;
        public List<ChatTurn> history = new List<ChatTurn>();
        public List<string> unlocked_facts = new List<string>();
    }

    [Serializable]
    public class ChatResponse
    {
        public string reply;
        public bool out_of_context;
        public bool refused_unauthorized_action;
        public string[] unlocked_facts;
        public string source;
    }

    [Serializable]
    public class AiReport
    {
        public string model;
        public string predicted_label;
        public float confidence;
        public string model_version;
        public float inference_ms;
        public string note;
    }

    [Serializable]
    public class PredictResponse
    {
        public string model;
        public string predicted_label;
        public float confidence;
        public string model_version;
        public int token_id;
        public string status;
        public string submission_id;
        public AiReport ai_report;
    }

    [Serializable]
    class ErrorResponse
    {
        public string error;
    }

    /// <summary>Pemanggil API server AI (milik Anggota B). Dipakai lewat StartCoroutine(...).</summary>
    public static class ApiClient
    {
        public static string BaseUrl = "http://127.0.0.1:5000";
        public const int TimeoutSeconds = 15;

        // ---------------- POST /chat ----------------
        public static IEnumerator PostChat(string message, List<ChatTurn> history, List<string> facts,
                                           Action<ChatResponse> onOk, Action<string> onFail)
        {
            var body = new ChatRequest { message = message };
            if (history != null) body.history = history;
            if (facts != null) body.unlocked_facts = facts;
            string json = JsonUtility.ToJson(body);

            using (var req = new UnityWebRequest(BaseUrl + "/chat", "POST"))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.downloadHandler = new DownloadHandlerBuffer();
                req.SetRequestHeader("Content-Type", "application/json");
                req.timeout = TimeoutSeconds;

                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (onFail != null) onFail(Describe(req));
                    yield break;
                }

                ChatResponse res;
                string parseError;
                if (!TryParse(req.downloadHandler.text, out res, out parseError) || string.IsNullOrEmpty(res.reply))
                {
                    if (onFail != null) onFail(parseError ?? "Balasan server kosong.");
                    yield break;
                }
                if (onOk != null) onOk(res);
            }
        }

        // ---------------- POST /predict (kirim gambar kartu) ----------------
        public static IEnumerator PostPredict(byte[] pngBytes, string wallet, int missionId,
                                              Action<PredictResponse> onOk, Action<string> onFail)
        {
            var form = new List<IMultipartFormSection>
            {
                new MultipartFormFileSection("file", pngBytes, "card.png", "image/png"),
                new MultipartFormDataSection("player_wallet", wallet ?? ""),
                new MultipartFormDataSection("mission_id", missionId.ToString())
            };

            using (var req = UnityWebRequest.Post(BaseUrl + "/predict", form))
            {
                req.timeout = TimeoutSeconds * 2;
                yield return req.SendWebRequest();

                if (req.result != UnityWebRequest.Result.Success)
                {
                    if (onFail != null) onFail(Describe(req));
                    yield break;
                }

                PredictResponse res;
                string parseError;
                if (!TryParse(req.downloadHandler.text, out res, out parseError) || string.IsNullOrEmpty(res.predicted_label))
                {
                    if (onFail != null) onFail(parseError ?? "Balasan server kosong.");
                    yield break;
                }
                if (onOk != null) onOk(res);
            }
        }

        // ---------------- pembantu ----------------
        static bool TryParse<T>(string json, out T result, out string error) where T : class
        {
            result = null;
            error = null;
            try
            {
                result = JsonUtility.FromJson<T>(json);
                if (result == null) error = "Balasan server tidak bisa dibaca.";
            }
            catch (Exception e)
            {
                error = "Balasan server tidak bisa dibaca: " + e.Message;
            }
            return result != null;
        }

        static string Describe(UnityWebRequest req)
        {
            string body = req.downloadHandler != null ? req.downloadHandler.text : "";
            if (!string.IsNullOrEmpty(body))
            {
                try
                {
                    var err = JsonUtility.FromJson<ErrorResponse>(body);
                    if (err != null && !string.IsNullOrEmpty(err.error)) return err.error;
                }
                catch (Exception) { /* abaikan, pakai pesan umum di bawah */ }
            }

            switch (req.result)
            {
                case UnityWebRequest.Result.ConnectionError:
                    return "Tidak bisa terhubung ke server AI di " + BaseUrl + ". Pastikan app.py sudah dijalankan.";
                case UnityWebRequest.Result.ProtocolError:
                    return "Server AI membalas error " + req.responseCode + ".";
                case UnityWebRequest.Result.DataProcessingError:
                    return "Data dari server AI rusak.";
                default:
                    return string.IsNullOrEmpty(req.error) ? "Terjadi kesalahan jaringan." : req.error;
            }
        }
    }
}
