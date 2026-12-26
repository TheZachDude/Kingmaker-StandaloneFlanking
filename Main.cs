using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Kingmaker;
using Kingmaker.Controllers.Combat;
using Kingmaker.Blueprints.Facts;
using Kingmaker.Designers.Mechanics.Facts;
using Kingmaker.EntitySystem.Entities;
using Kingmaker.RuleSystem;
using Kingmaker.RuleSystem.Rules;
using Kingmaker.RuleSystem.Rules.Damage;
using Kingmaker.UnitLogic;
using UnityEngine;
using UnityModManagerNet;

namespace StandaloneFlanking
{
    // 1. Réglages sauvegardés automatiquement par Unity Mod Manager
    public class Settings : UnityModManager.ModSettings
    {
        public float PlayerMinAngle = 145f;        // Plus strict pour le joueur (proche de 180°)
        public float AIMinAngle = 110f;            // Plus souple pour l'IA
        public bool EnablePetAdjacentFlank = true; // Flanquement côte à côte pour maître + compagnon animal
        public bool DisableRangedFlanking = false;  // Empêche les attaques à distance de profiter du flanquement
        public bool ShowDebugCones = false;        // Affiche les cônes vert/rouge au sol en combat

        public override void Save(UnityModManager.ModEntry modEntry)
        {
            Save(this, modEntry);
        }
    }

    // Mémorise l'attaquant en cours d'évaluation pendant un jet d'attaque
    public struct AttackContext
    {
        public UnitEntityData Attacker;
        public bool IsRanged;
    }

    // 2. Point d'entrée du mod
    public static class Main
    {
        public static bool Enabled;
        public static Settings Settings;
        public static UnityModManager.ModEntry.ModLogger Logger;
        public static readonly Stack<AttackContext> AttackStack = new Stack<AttackContext>();
        private static GameObject _visualizerObject;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Logger = modEntry.Logger;
            Settings = Settings.Load<Settings>(modEntry);

            modEntry.OnToggle = OnToggle;
            modEntry.OnGUI = OnGUI;
            modEntry.OnSaveGUI = OnSaveGUI;

            var harmony = new Harmony(modEntry.Info.Id);
            harmony.PatchAll(Assembly.GetExecutingAssembly());

            _visualizerObject = new GameObject("StandaloneFlankingVisualizer");
            _visualizerObject.AddComponent<FlankingVisualizer>();
            UnityEngine.Object.DontDestroyOnLoad(_visualizerObject);

            Logger.Log("Standalone Proper Flanking loaded successfully.");
            return true;
        }

        private static bool OnToggle(UnityModManager.ModEntry modEntry, bool value)
        {
            Enabled = value;
            return true;
        }

        // Menu réglable en jeu via Ctrl + F10
        private static void OnGUI(UnityModManager.ModEntry modEntry)
        {
            GUILayout.Label($"Player minimum flanking angle (strict): {Settings.PlayerMinAngle:F0}°");
            Settings.PlayerMinAngle = GUILayout.HorizontalSlider(Settings.PlayerMinAngle, 90f, 175f, GUILayout.Width(300));

            GUILayout.Space(10);

            GUILayout.Label($"AI minimum flanking angle (lenient): {Settings.AIMinAngle:F0}°");
            Settings.AIMinAngle = GUILayout.HorizontalSlider(Settings.AIMinAngle, 60f, 175f, GUILayout.Width(300));

            GUILayout.Space(10);

            Settings.EnablePetAdjacentFlank = GUILayout.Toggle(
                Settings.EnablePetAdjacentFlank,
                " Allow adjacent flanking with Animal Companion (Pack Flanking / Mad Dog style)"
            );

            GUILayout.Space(5);

            Settings.DisableRangedFlanking = GUILayout.Toggle(
                Settings.DisableRangedFlanking,
                " Prevent ranged attacks from benefiting from flanking (tabletop Sneak Attack rule)"
            );

            GUILayout.Space(10);

            Settings.ShowDebugCones = GUILayout.Toggle(
                Settings.ShowDebugCones,
                " [Debug / Tactical] Show flanking zones in combat (Green = Party, Yellow = Allies/Summons, Red = Enemies)"
            );
        }

        private static void OnSaveGUI(UnityModManager.ModEntry modEntry)
        {
            Settings.Save(modEntry);
        }

        // Vérifie si une unité est consciente et capable de menacer une cible
        public static bool CanThreaten(UnitEntityData unit)
        {
            return unit != null
                && !unit.Descriptor.State.IsDead
                && unit.Descriptor.State.CanAct;
        }

        // 3. Calcul géométrique sur le plan horizontal (X, Z)
        public static bool AreOppositePositions(UnitEntityData target, UnitEntityData attackerA, UnitEntityData attackerB)
        {
            if (Settings.EnablePetAdjacentFlank && IsMasterAndPet(attackerA, attackerB))
            {
                return true;
            }

            bool isPlayerTeam = attackerA.IsPlayerFaction || attackerB.IsPlayerFaction;
            float requiredAngle = isPlayerTeam ? Settings.PlayerMinAngle : Settings.AIMinAngle;

            Vector2 toA = new Vector2(attackerA.Position.x - target.Position.x, attackerA.Position.z - target.Position.z).normalized;
            Vector2 toB = new Vector2(attackerB.Position.x - target.Position.x, attackerB.Position.z - target.Position.z).normalized;

            float angle = Vector2.Angle(toA, toB);
            return angle >= requiredAngle;
        }

        private static bool IsMasterAndPet(UnitEntityData unitA, UnitEntityData unitB)
        {
            return (unitA.Descriptor.Pet != null && unitA.Descriptor.Pet == unitB)
                || (unitB.Descriptor.Pet != null && unitB.Descriptor.Pet == unitA);
        }
        public static bool HasValidFlankingPartnerWithFeat(UnitEntityData attacker, UnitEntityData target, BlueprintFact feat)
        {
            if (attacker == null || target == null || target.CombatState == null) return false;
            if (!CanThreaten(attacker)) return false;

            bool hasSoloTactics = attacker.Descriptor.State.Features.SoloTactics;
            BlueprintUnitFact unitFact = feat as BlueprintUnitFact;

            foreach (var ally in target.CombatState.EngagedBy)
            {
                if (ally == attacker || !CanThreaten(ally)) continue;

                // L'allié doit être réellement en position de flanquement avec l'attaquant
                if (AreOppositePositions(target, attacker, ally))
                {
                    if (hasSoloTactics || (unitFact != null && ally.Descriptor.HasFact(unitFact)))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    // 4. Patchs Harmony : Capture de l'attaquant exact pendant les calculs d'attaque
    [HarmonyPatch(typeof(RuleAttackRoll), nameof(RuleAttackRoll.OnTrigger))]
    public static class RuleAttackRoll_OnTrigger_Patch
    {
        public static void Prefix(RuleAttackRoll __instance)
        {
            if (!Main.Enabled) return;
            bool isRanged = __instance.Weapon != null && __instance.Weapon.Blueprint.IsRanged;
            Main.AttackStack.Push(new AttackContext { Attacker = __instance.Initiator, IsRanged = isRanged });
        }

        public static void Finalizer()
        {
            if (Main.AttackStack.Count > 0) Main.AttackStack.Pop();
        }
    }

    [HarmonyPatch(typeof(RuleCalculateAttackBonus), nameof(RuleCalculateAttackBonus.OnTrigger))]
    public static class RuleCalculateAttackBonus_OnTrigger_Patch
    {
        public static void Prefix(RuleCalculateAttackBonus __instance)
        {
            if (!Main.Enabled) return;
            bool isRanged = __instance.Weapon != null && __instance.Weapon.Blueprint.IsRanged;
            Main.AttackStack.Push(new AttackContext { Attacker = __instance.Initiator, IsRanged = isRanged });
        }

        public static void Finalizer()
        {
            if (Main.AttackStack.Count > 0) Main.AttackStack.Pop();
        }
    }

    // 5. Patch Harmony : Vérification individuelle du flanquement
    [HarmonyPatch(typeof(UnitCombatState), nameof(UnitCombatState.IsFlanked), MethodType.Getter)]
    public static class UnitCombatState_IsFlanked_Patch
    {
        public static void Postfix(UnitCombatState __instance, ref bool __result)
        {
            if (!Main.Enabled || !__result) return;

            UnitEntityData target = __instance.Unit;

            // On ne garde que les attaquants conscients et capables d'agir
            var validAttackers = new List<UnitEntityData>();
            foreach (var u in __instance.EngagedBy)
            {
                if (Main.CanThreaten(u))
                {
                    validAttackers.Add(u);
                }
            }

            if (validAttackers.Count < 2)
            {
                __result = false;
                return;
            }

            // Si on est au milieu d'un jet d'attaque, on vérifie spécifiquement l'attaquant actuel
            if (Main.AttackStack.Count > 0)
            {
                AttackContext ctx = Main.AttackStack.Peek();

                if (ctx.IsRanged)
                {
                    if (Main.Settings.DisableRangedFlanking)
                    {
                        __result = false;
                        return;
                    }
                    // Si le joueur autorise le flanquement à distance, on vérifie simplement qu'une paire au corps à corps flanque la cible
                }
                else if (ctx.Attacker != null)
                {
                    // Attaque au corps à corps : l'attaquant actuel doit lui-même être en position opposée à un autre allié
                    if (!validAttackers.Contains(ctx.Attacker))
                    {
                        __result = false;
                        return;
                    }

                    foreach (var ally in validAttackers)
                    {
                        if (ally == ctx.Attacker) continue;
                        if (Main.AreOppositePositions(target, ctx.Attacker, ally))
                        {
                            __result = true;
                            return;
                        }
                    }

                    __result = false;
                    return;
                }
            }

            // Cas général (hors jet d'attaque ou attaque à distance autorisée) : au moins une paire valide
            for (int i = 0; i < validAttackers.Count; i++)
            {
                for (int j = i + 1; j < validAttackers.Count; j++)
                {
                    if (Main.AreOppositePositions(target, validAttackers[i], validAttackers[j]))
                    {
                        __result = true;
                        return;
                    }
                }
            }

            __result = false;
        }
    }
    // 5b. Patch Harmony : Outflank exige que le partenaire opposé possède le don (ou Solo Tactics)
    [HarmonyPatch(typeof(OutflankAttackBonus), nameof(OutflankAttackBonus.OnEventAboutToTrigger))]
    public static class OutflankAttackBonus_Patch
    {
        public static bool Prefix(OutflankAttackBonus __instance, RuleCalculateAttackBonus evt)
        {
            if (!Main.Enabled) return true;
            return Main.HasValidFlankingPartnerWithFeat(evt.Initiator, evt.Target, __instance.Fact?.Blueprint);
        }
    }

    // 5c. Patch Harmony : Precise Strike exige que le partenaire opposé possède le don (ou Solo Tactics)
    [HarmonyPatch(typeof(PreciseStrike), nameof(PreciseStrike.OnEventAboutToTrigger))]
    public static class PreciseStrike_Patch
    {
        public static bool Prefix(PreciseStrike __instance, RulePrepareDamage evt)
        {
            if (!Main.Enabled) return true;
            return Main.HasValidFlankingPartnerWithFeat(evt.Initiator, evt.Target, __instance.Fact?.Blueprint);
        }
    }
    // 6. Visualiseur de débogage : dessine les cônes vert (alliés) et rouge (ennemis) au sol
    public class FlankingVisualizer : MonoBehaviour
    {
        private readonly List<LineRenderer> _pool = new List<LineRenderer>();
        private Material _lineMaterial;
        private const int ArcSegments = 16;

        private void Awake()
        {
            Shader shader = Shader.Find("Sprites/Default");
            _lineMaterial = new Material(shader);
        }

        private void Update()
        {
            if (!Main.Enabled || !Main.Settings.ShowDebugCones || Game.Instance?.State?.Units == null)
            {
                HideAll();
                return;
            }

            int usedCount = 0;

            foreach (UnitEntityData target in Game.Instance.State.Units)
            {
                if (target == null || !target.IsInCombat || target.Descriptor.State.IsDead) continue;
                if (target.CombatState == null || target.CombatState.EngagedBy.Count == 0) continue;

                foreach (UnitEntityData engager in target.CombatState.EngagedBy)
                {
                    if (!Main.CanThreaten(engager)) continue;

                    bool isPlayerControlled = engager.IsPlayerFaction && engager.IsDirectlyControllable;
                    bool isAlliedNPC = !isPlayerControlled && !engager.IsPlayersEnemy;

                    float requiredAngle = engager.IsPlayerFaction ? Main.Settings.PlayerMinAngle : Main.Settings.AIMinAngle;
                    Color coneColor;

                    if (isPlayerControlled)
                    {
                        coneColor = new Color(0.15f, 0.9f, 0.25f, 0.8f); // Vert : groupe contrôlé par le joueur
                    }
                    else if (isAlliedNPC)
                    {
                        coneColor = new Color(1.0f, 0.85f, 0.1f, 0.8f);  // Jaune : créatures conjurées et PNJ alliés
                    }
                    else
                    {
                        coneColor = new Color(0.95f, 0.2f, 0.2f, 0.8f);  // Rouge : ennemis
                    }

                    LineRenderer lr = GetOrCreateRenderer(usedCount++);
                    DrawFlankingCone(lr, target, engager, requiredAngle, coneColor);
                }
            }

            for (int i = usedCount; i < _pool.Count; i++)
            {
                if (_pool[i].enabled) _pool[i].enabled = false;
            }
        }

        private void DrawFlankingCone(LineRenderer lr, UnitEntityData target, UnitEntityData engager, float requiredAngle, Color color)
        {
            Vector3 oppositeDir = target.Position - engager.Position;
            oppositeDir.y = 0f;
            if (oppositeDir.sqrMagnitude < 0.001f)
            {
                lr.enabled = false;
                return;
            }
            oppositeDir.Normalize();

            float halfConeAngle = Mathf.Clamp(180f - requiredAngle, 1f, 179f);
            float radius = target.Corpulence + 2.5f;
            Vector3 center = new Vector3(target.Position.x, target.Position.y + 0.15f, target.Position.z);

            int totalPoints = ArcSegments + 3;
            lr.positionCount = totalPoints;
            lr.startColor = color;
            lr.endColor = color;

            lr.SetPosition(0, center);

            for (int i = 0; i <= ArcSegments; i++)
            {
                float t = (float)i / ArcSegments;
                float angleOffset = Mathf.Lerp(-halfConeAngle, halfConeAngle, t);
                Vector3 rayDir = Quaternion.Euler(0f, angleOffset, 0f) * oppositeDir;
                lr.SetPosition(i + 1, center + rayDir * radius);
            }

            lr.SetPosition(totalPoints - 1, center);
            lr.enabled = true;
        }

        private LineRenderer GetOrCreateRenderer(int index)
        {
            if (index < _pool.Count) return _pool[index];

            GameObject go = new GameObject($"FlankingCone_{index}");
            go.transform.SetParent(transform);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.material = _lineMaterial;
            lr.startWidth = 0.08f;
            lr.endWidth = 0.08f;
            lr.useWorldSpace = true;
            lr.loop = false;

            _pool.Add(lr);
            return lr;
        }

        private void HideAll()
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].enabled) _pool[i].enabled = false;
            }
        }
    }
}