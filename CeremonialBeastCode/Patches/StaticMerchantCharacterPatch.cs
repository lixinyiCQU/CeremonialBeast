using System.Linq;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace CeremonialBeast.CeremonialBeastCode.Patches;

internal static class StaticMerchantCharacterPatch
{
    private static bool IsStaticBeastMerchant(NMerchantCharacter character) =>
        // BaseLib wraps the artwork's original root when instantiating the merchant character.
        character.FindChildren("SpineSprite", nameof(TextureRect), recursive: true, owned: false)
            .OfType<TextureRect>().Any(image => image.Texture?.ResourcePath ==
                "res://CeremonialBeast/images/character_rooms/ceremonial_beast_merchant.png");

    [HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter._Ready))]
    private static class ReadyPatch
    {
        private static bool Prefix(NMerchantCharacter __instance) => !IsStaticBeastMerchant(__instance);
    }

    [HarmonyPatch(typeof(NMerchantCharacter), nameof(NMerchantCharacter.PlayAnimation))]
    private static class PlayAnimationPatch
    {
        private static bool Prefix(NMerchantCharacter __instance) => !IsStaticBeastMerchant(__instance);
    }
}
