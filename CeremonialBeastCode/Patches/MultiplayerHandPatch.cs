using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using BeastCharacter = CeremonialBeast.CeremonialBeastCode.Character.CeremonialBeast;

namespace CeremonialBeast.CeremonialBeastCode.Patches;

internal static class MultiplayerHandPatch
{
    private const string ImageDirectory = "res://CeremonialBeast/images/ui/hands/";

    private static void SetPath(CharacterModel character, string pose, ref string path)
    {
        if (character is BeastCharacter)
        {
            path = $"{ImageDirectory}multiplayer_hand_ceremonial_beast_{pose}.png";
        }
    }

    private static void ShowNeutralPose(NHandImage hand) =>
        hand.GetNode<TextureRect>("TextureRect").Texture = hand.Player.Character.ArmPointingTexture;

    [HarmonyPatch(typeof(CharacterModel), "ArmPointingTexturePath", MethodType.Getter)]
    private static class Point
    {
        private static void Postfix(CharacterModel __instance, ref string __result) =>
            SetPath(__instance, "point", ref __result);
    }

    [HarmonyPatch(typeof(CharacterModel), "ArmRockTexturePath", MethodType.Getter)]
    private static class Rock
    {
        private static void Postfix(CharacterModel __instance, ref string __result) =>
            SetPath(__instance, "rock", ref __result);
    }

    [HarmonyPatch(typeof(CharacterModel), "ArmPaperTexturePath", MethodType.Getter)]
    private static class Paper
    {
        private static void Postfix(CharacterModel __instance, ref string __result) =>
            SetPath(__instance, "paper", ref __result);
    }

    [HarmonyPatch(typeof(CharacterModel), "ArmScissorsTexturePath", MethodType.Getter)]
    private static class Scissors
    {
        private static void Postfix(CharacterModel __instance, ref string __result) =>
            SetPath(__instance, "scissors", ref __result);
    }

    [HarmonyPatch(typeof(NHandImage), nameof(NHandImage.DoFightMove))]
    private static class FightPreparation
    {
        private static void Postfix(NHandImage __instance)
        {
            if (__instance.Player.Character is BeastCharacter)
            {
                ShowNeutralPose(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(NHandImage), "SetTextureToFightMove")]
    private static class RelicGrab
    {
        private static bool Prefix(NHandImage __instance)
        {
            if (__instance.Player.Character is BeastCharacter &&
                AccessTools.Field(typeof(NHandImage), "_state").GetValue(__instance)?.ToString() == "GrabbingRelic")
            {
                ShowNeutralPose(__instance);
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(NHandImage), nameof(NHandImage.SetSkipped))]
    private static class SkippedFight
    {
        private static void Postfix(NHandImage __instance)
        {
            if (__instance.Player.Character is BeastCharacter)
            {
                ShowNeutralPose(__instance);
            }
        }
    }
}
