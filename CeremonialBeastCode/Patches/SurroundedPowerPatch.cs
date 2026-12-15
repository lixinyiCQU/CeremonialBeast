using System;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using BeastCharacter = CeremonialBeast.CeremonialBeastCode.Character.CeremonialBeast;

namespace CeremonialBeast.CeremonialBeastCode.Patches;

[HarmonyPatch(typeof(SurroundedPower), "FlipScale", new Type[] { typeof(Node2D) })]
internal static class SurroundedPowerNodePatch
{
    private static bool Prefix(SurroundedPower __instance, Node2D? body, ref Task __result)
    {
        if (__instance.Owner.Player?.Character is not BeastCharacter || body == null
            || !body.HasMeta("ceremonial_beast_player"))
        {
            return true;
        }

        float x = body.Scale.X;
        if ((__instance.Facing == SurroundedPower.Direction.Right && x > 0f) ||
            (__instance.Facing == SurroundedPower.Direction.Left && x < 0f))
        {
            body.Scale *= new Vector2(-1f, 1f);
        }
        __result = Task.CompletedTask;
        return false;
    }
}
