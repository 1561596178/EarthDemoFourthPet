using HarmonyLib;
using Il2Cpp;

namespace EarthDemoFourthPet;

[HarmonyPatch(typeof(Slot), "Update")]
internal static class SlotUpdatePatch
{
    private static void Prefix(Slot __instance)
    {
        Core.Instance?.OnSlotUpdateEnter(__instance);
    }

    private static void Postfix(Slot __instance)
    {
        Core.Instance?.OnSlotUpdateExit(__instance);
    }
}

[HarmonyPatch(typeof(GameManager), "ChangeBattlePet")]
internal static class ChangeBattlePetPatch
{
    private static bool Prefix(GameManager __instance, string petId, int slotNum)
    {
        return Core.Instance == null || !Core.Instance.TryRedirectChangeBattlePet(__instance, petId, slotNum);
    }
}

[HarmonyPatch(typeof(GameManager), "ClearBattlePet")]
internal static class ClearBattlePetPatch
{
    private static bool Prefix(GameManager __instance, int slotNum)
    {
        return Core.Instance == null || !Core.Instance.TryRedirectClearBattlePet(__instance, slotNum);
    }
}

[HarmonyPatch(typeof(MainUi), "ShowSettleUi")]
internal static class ShowSettleUiPatch
{
    private static void Postfix(MainUi __instance)
    {
        Core.Instance?.OnSettleUiShown();
    }
}

[HarmonyPatch(typeof(GameManager), "RecoverBattlePet")]
internal static class RecoverBattlePetPatch
{
    private static void Postfix(GameManager __instance)
    {
        Core.Instance?.OnNativeRecoverBattlePets(__instance);
    }
}

[HarmonyPatch(typeof(GameManager), "MakeAllPetDie")]
internal static class MakeAllPetDiePatch
{
    private static void Postfix(GameManager __instance)
    {
        Core.Instance?.OnNativeMakeAllPetDie(__instance);
    }
}
