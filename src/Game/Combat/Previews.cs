using System.Collections.Generic;
using System.Linq;
using AccessMod.Core;
using HarmonyLib;
using Wiz;
using Wiz.Combat;
using Wiz.Combat.Utility;

namespace AccessMod
{
    /// <summary>What the game is drawing over the board to show what would happen. Nothing is worked out here: the game's own preview is
    /// asked for as the mouse would ask for it, and only the parts it draws are kept.</summary>
    internal static class Previews
    {
        private static EffectResults _drawn;

        [HarmonyPatch(typeof(PreviewHandler), "ShowEffectResults")]
        private static class Shown
        {
            private static void Postfix(EffectResults results, CombatHandler ____combat) => Hook.Run("preview", () =>
            {
                if (!Fighters.IsReal(____combat)) return;
                _drawn = results;
                Targeting.PreviewDrawn();
            });
        }

        [HarmonyPatch(typeof(PreviewHandler), "HideEffectResults")]
        private static class Hidden
        {
            private static void Prefix(CombatHandler ____combat) => Hook.Run("preview hidden", () =>
            {
                if (Fighters.IsReal(____combat)) _drawn = null;
            });
        }

        /// <summary>The game writes the effects on one target in a row with only spaces between. Each is kept as it is made, to tell them apart.</summary>
        [HarmonyPatch(typeof(EffectPreviewHelper), "GetInstanceText")]
        private static class Effect
        {
            private static void Postfix(IGrouping<string, PreviewInstance> grp, string __result) => Hook.Run("preview effect", () =>
            {
                if (!string.IsNullOrWhiteSpace(__result)) Effects[__result.Trim()] = Kind(grp.First().type);
            });
        }

        private static readonly Dictionary<string, EffectKind> Effects = new Dictionary<string, EffectKind>();

        private static EffectKind Kind(PreviewInstanceType type)
        {
            switch (type)
            {
                case PreviewInstanceType.Damage:
                case PreviewInstanceType.HealthLoss: return EffectKind.Damage;
                case PreviewInstanceType.Heal: return EffectKind.Heal;
                case PreviewInstanceType.StatusEffect: return EffectKind.Status;
                default: return EffectKind.Other;
            }
        }

        private static IEnumerable<PreviewEffect> Split(string text)
        {
            text = text.Trim();
            while (text.Length > 0)
            {
                var rest = text;
                var next = Effects.Keys.Where(e => rest == e || rest.StartsWith(e + " ", System.StringComparison.Ordinal)).OrderByDescending(e => e.Length).FirstOrDefault() ?? rest;
                yield return new PreviewEffect { Text = Texts.Brackets(next), Kind = Effects.TryGetValue(next, out var kind) ? kind : EffectKind.Other };
                text = rest.Substring(next.Length).TrimStart();
            }
        }

        /// <summary>The die counts as dragged only for the length of this call. Left set, the game would drop it at once, as no mouse button is down.</summary>
        public static void OnSpell(Spell spell, Dice dice, bool on)
        {
            var combat = spell.Combat;
            if (combat.controls.diceBeingDragged != null || spell.Gizmo == null) return;
            if (on && (dice == null || !combat.AllowSoftInput)) return;
            try
            {
                combat.controls.diceBeingDragged = on ? dice : null;
                combat.previews.HoverSpell(spell, on);
            }
            finally { combat.controls.diceBeingDragged = null; }
        }

        /// <summary>Said by itself after the focused line, unless that is turned off.</summary>
        public static void SayIfDrawn()
        {
            if (!Settings.PreviewOnFocus) return;
            var preview = Read();
            if (preview != null && !preview.Empty) Speech.RaiseLast(() => preview);
        }

        public static void Say()
        {
            var preview = Read();
            var reply = new Reply { EmptyKey = "preview.none" };
            if (preview != null) reply.Lines.Add(preview);
            Speech.Raise(() => reply);
        }

        /// <summary>The spell whose effect is being drawn: the one looking for a target, or the one the held die is over.</summary>
        private static Spell Casting => Targeting.Caster as Spell ?? Host.Node?.Id.Reference as Spell;

        /// <summary>The same choices as PreviewHandler.ShowEffectResults makes about what to draw.</summary>
        private static PreviewShown Read()
        {
            var results = _drawn;
            if (results == null) return null;
            var preview = new PreviewShown { Note = results.arrowText == null || !Targeting.Active ? null : Texts.Brackets(results.arrowText) };
            var by = new Dictionary<Entity, PreviewShown.Outcome>();
            PreviewShown.Outcome For(Entity entity)
            {
                if (!by.TryGetValue(entity, out var outcome))
                {
                    by[entity] = outcome = new PreviewShown.Outcome { Who = Fighters.Of(entity) };
                    preview.Outcomes.Add(outcome);
                }
                return outcome;
            }

            foreach (var change in results.entityChanges.OfType<EffectResults.UnitChange>())
            {
                if (change.healthResult != change.unit.health)
                {
                    if (change.healthResult <= 0) For(change.unit).DeathWord = AbstractDataTable<LocTable>.I.previewUi.killLoc.Get();
                    For(change.unit).Before = change.unit.health;
                    For(change.unit).Health = change.healthResult;
                }
                foreach (var status in change.statusChanges)
                {
                    if (!status.statusEffect.showPreviewStackChanges) continue;
                    var has = change.unit.GetStatus(status.statusEffect);
                    bool block = status.statusEffect.gizmoType == StatusEffectEntry.GizmoType.Block;
                    bool drawn = has?.gizmo != null ? block || status.stacksResult < has.Stacks : block;
                    int before = has?.Stacks ?? 0;
                    if (drawn) For(change.unit).Statuses.Add(new StatusShown { Status = status.statusEffect.nameLoc.Get(), Change = status.statusEffect.statusPresentation == StatusEffectPresentation.Number ? status.stacksResult - before : (int?)null,
                        Now = status.stacksResult, Gone = status.stacksResult == 0, IsBlock = block });
                }
            }
            foreach (var text in results.entityTexts)
                if (text.Key != null && !string.IsNullOrEmpty(text.Value)) For(text.Key).Effects.AddRange(Split(text.Value));
            foreach (var change in results.entityChanges.OfType<EffectResults.SpellChange>())
            {
                int moved = change.usesResult - change.spell.usesLeft;
                // Casting always takes one charge from the spell that is cast. Anything else is worth saying.
                if (moved == 0 || change.spell.Data.HasUnlimitedUses || moved == -1 && change.spell == Casting) continue;
                preview.Charges.Add(new StatusShown { Status = Fighters.NameOf(change.spell), Change = moved, Now = change.usesResult });
            }
            return preview;
        }
    }
}
