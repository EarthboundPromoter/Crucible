using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Wiz;
using Wiz.Character;
using Wiz.Combat;
using Wiz.CombatEffects;
using Wiz.UI;

namespace AccessMod
{
    /// <summary>What happens in a fight, at the moment the game shows it. A fight is worked out first and played afterwards as a list of
    /// outcomes; these hooks sit on the playing of them, which the simulated fights never reach. Each still checks for a copy.</summary>
    internal static class Hits
    {
        private static readonly HitMerger Merger = new HitMerger(Speech.Clean, e => Speech.Raise(() => e));
        private static readonly HashSet<StatusEffect> Ended = new HashSet<StatusEffect>();
        private static HashSet<Dice> _dice = new HashSet<Dice>();

        /// <summary>The game has finished playing something out, so nothing more belongs to what is held back.</summary>
        public static void Settle()
        {
            Merger.Flush();
            Ended.Clear();
        }

        /// <summary>The dice that came up or changed since the last time this was asked.</summary>
        public static HashSet<Dice> TakeDice()
        {
            var taken = _dice;
            _dice = new HashSet<Dice>();
            return taken;
        }

        /// <summary>Between one side's turn and the other's. Block that runs out then does so by itself, each time.</summary>
        private static bool _between;

        public static void TurnBegun() => _between = false;

        private static void Changed(StatusShown status)
        {
            if (Merger.Took(status, Settings.BlockLeft)) return;
            if (status.IsBlock && _between && (status.Gone || status.Change < 0)) return;
            Merger.Status(status);
        }

        private static void Tell(SpeechEvent e)
        {
            Merger.Flush();
            Speech.Raise(() => e);
        }

        private static void Rolled(Dice dice)
        {
            if (dice != null && !dice.IsCopy && Fighters.IsReal(dice.Combat)) _dice.Add(dice);
        }

        private static void Used(EntityWithEffects item)
        {
            if (item.IsCopy) return;
            var name = Fighters.NameOf(item);
            if (!string.IsNullOrEmpty(name)) Tell(new ItemUsed { Name = name });
        }

        // ---- health, numbers, statuses, deaths ----

        [HarmonyPatch(typeof(HealthValueOutcome), nameof(HealthValueOutcome.Run))]
        private static class Health
        {
            private static void Prefix(Unit ____unit, int ____newValue) => Hook.Run("health", () =>
            {
                if (!Fighters.IsReal(____unit) || ____unit.gizmo == null) return;
                Merger.Health(new HealthShown { Who = Fighters.Of(____unit), Before = Fighters.ShownHealth(____unit.gizmo.healthBar), After = ____newValue });
            });
        }

        [HarmonyPatch(typeof(PopTextGizmoController), nameof(PopTextGizmoController.CreateGizmoForEntity))]
        private static class PopOverSomeone
        {
            private static void Postfix(PopText popText, Entity entity) => Hook.Run("pop text", () =>
            {
                if (popText?.config == null || entity != null && entity.IsCopy) return;
                if (entity != null && Blocked(popText.text) is int blocked)
                {
                    Merger.Block(new BlockShown { Who = Fighters.Of(entity), Blocked = blocked });
                    return;
                }
                Merger.Pop(new PopShown { Who = entity == null ? null : Fighters.Of(entity), Text = Texts.Brackets(popText.text) });
            });
        }

        /// <summary>The game writes "Blocked 5" over whoever blocked. This is that line taken apart again.</summary>
        private static int? Blocked(string text)
        {
            var word = AbstractDataTable<LocTable>.I.popTexts.blockedLoc.Get();
            return text != null && text.StartsWith(word + " ", StringComparison.Ordinal) && int.TryParse(text.Substring(word.Length), out int amount) ? amount : (int?)null;
        }

        /// <summary>Text that pops up somewhere on the screen. The game's refusals come this way.</summary>
        [HarmonyPatch(typeof(PopTextGizmoController), nameof(PopTextGizmoController.CreateGizmo))]
        private static class PopSomewhere
        {
            private static void Postfix(PopText popText) => Hook.Run("pop text", () =>
            {
                if (popText == null || _goldTold == Time.frameCount && IsGold(popText.text)) return;
                bool warning = popText.config == AbstractDataTable<UiTable>.I.popTexts.warningConfig;
                bool answers = warning && Commands.JustUsed;
                Speech.Raise(() => new TextShown { Category = warning ? Category.Warning : Category.Announcement, Text = Counted(popText.text), AnswersKeyPress = answers });
            });
        }

        /// <summary>Outside a fight a bare number pops up beside what it changed, and its colour is all that says which.</summary>
        private static string Counted(string text)
        {
            var shown = Texts.Brackets(text);
            if (shown == null || !Speech.Clean(shown).Any(char.IsDigit) || Speech.Clean(shown).Split(' ').Length > 2) return shown;
            var colors = AbstractDataTable<ColorsTable>.I;
            if (In(text, colors.healColor) || In(text, colors.damageColor)) return Plugin.Strings.Get("pop.health", Speech.Clean(shown));
            return IsGold(text) ? Plugin.Strings.Get("pop.gold", Speech.Clean(shown)) : shown;
        }

        private static bool In(string text, Color color) =>
            text != null && text.StartsWith("<color=#" + ColorUtility.ToHtmlStringRGBA(color) + ">", StringComparison.Ordinal);

        private static bool IsGold(string text) => In(text, new Color(1f, 0.96f, 0.3f));

        // ---- gold and shards ----

        private static int _goldTold = -1;

        private static void Gained(string text) => Speech.Raise(() => new TextShown { Category = Category.Announcement, Text = text });

        /// <summary>Gold flies to its counter wherever it comes from. Only for some of it a number pops up too, in the same frame after this, and
        /// that number is then not said.</summary>
        [HarmonyPatch(typeof(CurrencyGainAnimator), nameof(CurrencyGainAnimator.AnimateGoldGain))]
        private static class GoldGained
        {
            private static void Postfix(int addition) => Hook.Run("gold", () =>
            {
                if (addition <= 0) return;
                _goldTold = Time.frameCount;
                Gained(Plugin.Strings.Get("pop.gold", Speech.Clean("+" + addition)));
            });
        }

        [HarmonyPatch(typeof(CurrencyGainAnimator), nameof(CurrencyGainAnimator.AnimateShardsGain))]
        private static class ShardsGained
        {
            private static void Postfix(int addition) => Hook.Run("shards", () =>
            {
                if (addition > 0) Gained(Plugin.Strings.Get("status.plus", addition, Plugin.Strings.Get(addition == 1 ? "panel.shard" : "panel.shards")));
            });
        }

        [HarmonyPatch(typeof(EffectStacksChangeOutcome), nameof(EffectStacksChangeOutcome.DoRun))]
        private static class Stacks
        {
            private static void Prefix(IEntityWithStacks ____entityWithStacks, int ____newStacksAmount, int ____prevStacksAmount) => Hook.Run("status", () =>
            {
                if (!(____entityWithStacks is StatusEffect status) || status.IsCopy || !Fighters.IsReal(status.Combat)) return;
                if (status.gizmo == null || status.UnitOwner == null || status.UnitOwner.IsDead) return;
                if (status.entry.statusPresentation == StatusEffectPresentation.Hidden || status.entry.gizmoType == StatusEffectEntry.GizmoType.RollTrigger) return;
                bool block = Fighters.IsBlock(status.entry);
                bool gone = ____newStacksAmount == 0 && (block || !status.entry.allowZeroStacks);
                bool number = status.entry.statusPresentation == StatusEffectPresentation.Number;
                // One that shows no number looks the same after a change as before it.
                if (!gone && !number && ____prevStacksAmount != 0) return;
                if (gone) Ended.Add(status);
                Changed(new StatusShown
                {
                    Who = Fighters.Of(status.UnitOwner),
                    Status = status.entry.nameLoc.Get(),
                    Change = number ? ____newStacksAmount - ____prevStacksAmount : (int?)null,
                    Now = ____newStacksAmount,
                    Gone = gone,
                    IsBlock = block,
                });
            });
        }

        /// <summary>A status can also be taken away whole, without counting down.</summary>
        [HarmonyPatch(typeof(StatusEffect), nameof(StatusEffect.DestroyGizmo))]
        private static class StatusTaken
        {
            private static void Prefix(StatusEffect __instance, bool animate) => Hook.Run("status gone", () =>
            {
                var status = __instance;
                if (!animate || status.IsCopy || !Fighters.IsReal(status.Combat) || status.gizmo == null || !Ended.Add(status)) return;
                if (status.UnitOwner == null || status.UnitOwner.IsDead || status.entry.statusPresentation == StatusEffectPresentation.Hidden) return;
                Changed(new StatusShown { Who = Fighters.Of(status.UnitOwner), Status = status.entry.nameLoc.Get(), Gone = true, IsBlock = Fighters.IsBlock(status.entry) });
            });
        }

        [HarmonyPatch(typeof(UnitDeathOutcome), nameof(UnitDeathOutcome.Run))]
        private static class Death
        {
            private static void Prefix(Unit ____unit) => Hook.Run("death", () =>
            {
                if (Fighters.IsReal(____unit)) Tell(new FighterDied { Who = Fighters.Of(____unit) });
            });
        }

        // ---- who does what ----

        [HarmonyPatch(typeof(Enemy), nameof(Enemy.RunTurnAction))]
        private static class EnemyActs
        {
            private static void Prefix(Enemy __instance) => Hook.Run("enemy acts", () =>
            {
                if (!Fighters.IsReal(__instance)) return;
                _between = false;
                Tell(new FighterActs { Who = Fighters.Of(__instance) });
            });
        }

        [HarmonyPatch(typeof(Spell), nameof(Spell.PlayUseAnimation))]
        private static class SpellUsed { private static void Prefix(Spell __instance) => Hook.Run("spell used", () => Used(__instance)); }

        [HarmonyPatch(typeof(Potion), nameof(Potion.PlayUseAnimation))]
        private static class PotionUsed { private static void Prefix(Potion __instance) => Hook.Run("potion used", () => Used(__instance)); }

        [HarmonyPatch(typeof(Ritual), nameof(Ritual.PlayUseAnimation))]
        private static class RitualUsed { private static void Prefix(Ritual __instance) => Hook.Run("ritual used", () => Used(__instance)); }

        [HarmonyPatch(typeof(Artifact), nameof(Artifact.PlayUseAnimation))]
        private static class ArtifactUsed { private static void Prefix(Artifact __instance) => Hook.Run("artifact used", () => Used(__instance)); }

        // ---- dice ----

        [HarmonyPatch(typeof(PhysicsRollOutcome), nameof(PhysicsRollOutcome.DoRun))]
        private static class DieRolled { private static void Prefix(Dice ____dice) => Hook.Run("die rolled", () => Rolled(____dice)); }

        [HarmonyPatch(typeof(SpawnDiceOutcome), nameof(SpawnDiceOutcome.DoRun))]
        private static class DieMade { private static void Prefix(Dice ____dice) => Hook.Run("die made", () => Rolled(____dice)); }

        [HarmonyPatch(typeof(ModifyDiceOutcome), nameof(ModifyDiceOutcome.DoRun))]
        private static class DieChanged { private static void Prefix(Dice ____dice) => Hook.Run("die changed", () => Rolled(____dice)); }

        // ---- the end, and what is said ----

        [HarmonyPatch(typeof(CombatHandler), nameof(CombatHandler.RunState))]
        private static class StateChanged
        {
            private static void Prefix(CombatHandler __instance, CombatState newState) => Hook.Run("fight state", () =>
            {
                if (!Fighters.IsReal(__instance) || newState == null) return;
                Settle();
                _between = true;
                Plugin.Log.LogInfo("[fight] " + newState.GetType().Name);
                if (newState == __instance.combatVictoryState) Tell(new FightEnded { Ending = Ending.Victory });
                else if (newState == __instance.combatDefeatState) Tell(new FightEnded { Ending = Ending.Defeat });
            });
        }

        /// <summary>SetText is so short that the runtime may copy it into its callers, so the hook is on what it runs. That waits for menus to
        /// close and then for a delay, so the text is said once it is in the bubble.</summary>
        [HarmonyPatch(typeof(SpeechBubble), "ShowText")]
        private static class Bubble
        {
            private static void Postfix(string text, TMP_Text ___speechText, ref IEnumerator __result) => __result = Following(__result, text, ___speechText);

            private static IEnumerator Following(IEnumerator shown, string text, TMP_Text label)
            {
                bool said = false;
                while (shown.MoveNext())
                {
                    if (!said && label != null && label.text == text)
                    {
                        said = true;
                        Speech.Raise(() => new TextShown { Category = Category.Dialogue, Text = text });
                    }
                    yield return shown.Current;
                }
            }
        }
    }
}
