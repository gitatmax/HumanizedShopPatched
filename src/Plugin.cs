using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using Photon.Pun;
using UnityEngine;

namespace HumanizedShop;

// Rewrite of upgame's HumanizedShop 1.0.0 for current R.E.P.O. versions.
// GUID and config keys are unchanged so existing configs carry over.
[BepInPlugin(PluginGUID, PluginName, PluginVersion)]
public class Plugin : BaseUnityPlugin
{
    public const string PluginGUID = "upgame.REPO.HumanizedShop";
    public const string PluginName = "Humanized Shop";
    public const string PluginVersion = "1.1.0";

    internal static ManualLogSource Log = null!;
    internal static ConfigEntry<bool> FreeEnable = null!;
    internal static ConfigEntry<int> Probability = null!;
    internal static ConfigEntry<bool> AnnounceDiscount = null!;

    /// <summary>Fraction taken off every price for the current shop visit.</summary>
    internal static float Rebate;

    private void Awake()
    {
        Log = Logger;
        FreeEnable = Config.Bind("General", "Enable", true,
            "Whether shop items can randomly be free.");
        Probability = Config.Bind("General", "Probability", 5,
            new ConfigDescription("Percent chance that each shop item is free.",
                new AcceptableValueRange<int>(0, 100)));
        AnnounceDiscount = Config.Bind("General", "AnnounceDiscount", true,
            "Announce each shop visit's discount: on the truck screen for everyone, "
            + "and on the host's own screen.");

        var harmony = new Harmony(PluginGUID);
        harmony.PatchAll(typeof(ShopInitializePatch));
        harmony.PatchAll(typeof(GetValuePatch));
        Log.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }
}

[HarmonyPatch]
internal static class ShopInitializePatch
{
    // ShopInitialize() now just forwards to ShopInitialize(List<ItemSpawn>).
    // Pick the overload with the most parameters so this works on game
    // versions with or without the overload.
    private static MethodBase TargetMethod() =>
        AccessTools.GetDeclaredMethods(typeof(ShopManager))
            .Where(m => m.Name == "ShopInitialize")
            .OrderByDescending(m => m.GetParameters().Length)
            .First();

    private static void Prefix()
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsShop())
            return;
        Plugin.Rebate = CalculateDiscount();
        int percent = Mathf.RoundToInt(Plugin.Rebate * 100f);
        Plugin.Log.LogInfo($"Shop discount this visit: {percent}% off");

        if (Plugin.AnnounceDiscount.Value && percent > 0 && ShopManager.instance != null)
            ShopManager.instance.StartCoroutine(Announce(percent));
    }

    private static readonly FieldInfo? TruckScreenTyping =
        AccessTools.Field(typeof(TruckScreenText), "isTyping");

    // The truck screen is the one place a host-only mod can put text in
    // front of guests who don't have it: its custom messages are a vanilla
    // RPC. It drops anything sent while it is still typing out its own
    // lines, so wait for it to finish first. The coroutine runs on the
    // ShopManager, so it ends with the shop.
    private static IEnumerator Announce(int percent)
    {
        // Let the level finish loading before anything is shown.
        yield return new WaitForSeconds(4f);

        try
        {
            SemiFunc.UIFocusText($"Shop sale: {percent}% off", Color.white, Color.green, 8f);
        }
        catch (System.Exception e)
        {
            Plugin.Log.LogWarning($"Couldn't show the discount on screen: {e.Message}");
        }

        float waited = 0f;
        while (waited < 60f)
        {
            TruckScreenText screen = TruckScreenText.instance;
            if (screen != null && TruckScreenTyping?.GetValue(screen) is false)
                break;
            waited += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        // Guests' screens type at their own pace; give them a moment too.
        yield return new WaitForSeconds(2f);

        if (TruckScreenText.instance == null || !SemiFunc.RunIsShop())
            yield break;
        TruckScreenText.instance.MessageSendCustom("", $"Sale today: {percent}% off everything.", 0);
    }

    private static float CalculateDiscount()
    {
        float roll = Random.value;
        if (roll < 0.03f) return 0.9f - Random.value * 0.1f;
        if (roll < 0.10f) return 0.8f - Random.value * 0.1f;
        if (roll < 0.25f) return 0.7f - Random.value * 0.1f;
        if (roll < 0.55f) return 0.6f - Random.value * 0.4f;
        return 0.2f - Random.value * 0.2f;
    }
}

[HarmonyPatch(typeof(ItemAttributes), "GetValue")]
internal static class GetValuePatch
{
    // Let the game compute the price, then discount it (or make it free) and
    // re-sync the final value to clients.
    private static void Postfix(ref int ___value, PhotonView ___photonView)
    {
        if (!SemiFunc.IsMasterClientOrSingleplayer() || !SemiFunc.RunIsShop())
            return;

        int chance = Plugin.Probability.Value;
        // Range(0, 100) is 0-99, so "< chance" is exactly chance percent:
        // never at 0, always at 100.
        if (Plugin.FreeEnable.Value && Random.Range(0, 100) < chance)
            ___value = 0;
        else
            ___value = (int)Mathf.Max(1f, ___value * (1f - Plugin.Rebate));

        if (GameManager.Multiplayer() && ___photonView != null && ___photonView.ViewID != 0)
            ___photonView.RPC("GetValueRPC", RpcTarget.Others, ___value);
    }
}
