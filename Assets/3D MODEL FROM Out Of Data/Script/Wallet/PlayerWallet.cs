using System;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// ISEKAI IT - menyimpan alamat wallet pemain.
/// HANYA alamat publik (0x + 40 karakter). Jangan pernah simpan private key / seed phrase.
/// Cara baca dari skrip lain:  PlayerWallet.Address  /  PlayerWallet.HasWallet
/// </summary>
public static class PlayerWallet
{
    public enum Result { Ok, Empty, LooksLikeSeedPhrase, LooksLikePrivateKey, InvalidFormat }

    const string PrefsKey = "isekai_wallet_address";
    static readonly Regex AddressPattern = new Regex("^0[xX][0-9a-fA-F]{40}$");
    static readonly Regex HexPattern = new Regex("^(0[xX])?[0-9a-fA-F]+$");

    public static event Action<string> OnChanged;

    public static string Address { get { return PlayerPrefs.GetString(PrefsKey, ""); } }
    public static bool HasWallet { get { return !string.IsNullOrEmpty(Address); } }

    public static Result Validate(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return Result.Empty;
        string text = input.Trim();

        // ada spasi/enter di dalamnya -> kemungkinan seed phrase
        if (Regex.IsMatch(text, @"\s")) return Result.LooksLikeSeedPhrase;

        if (AddressPattern.IsMatch(text)) return Result.Ok;

        // 64 karakter hex (dengan atau tanpa 0x) -> kemungkinan private key
        if (HexPattern.IsMatch(text))
        {
            string hex = (text.StartsWith("0x") || text.StartsWith("0X")) ? text.Substring(2) : text;
            if (hex.Length == 64) return Result.LooksLikePrivateKey;
        }
        return Result.InvalidFormat;
    }

    public static bool TrySave(string input, out Result result)
    {
        result = Validate(input);
        if (result != Result.Ok) return false;

        string address = "0x" + input.Trim().Substring(2);
        PlayerPrefs.SetString(PrefsKey, address);
        PlayerPrefs.Save();
        if (OnChanged != null) OnChanged(address);
        return true;
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(PrefsKey);
        PlayerPrefs.Save();
        if (OnChanged != null) OnChanged("");
    }

    /// <summary>0x1234...abcd untuk tampilan singkat.</summary>
    public static string Short(string address)
    {
        if (string.IsNullOrEmpty(address) || address.Length < 12) return address;
        return address.Substring(0, 6) + "..." + address.Substring(address.Length - 4);
    }
}
