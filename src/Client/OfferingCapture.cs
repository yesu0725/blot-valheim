using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace Blot
{
    // The Obliterator burns on whichever client OWNS its ZDO, inside the Incinerate
    // coroutine. Conversions remove items before inventory.RemoveAll(), so the snapshot is
    // taken right after the coroutine's first `m_container.GetInventory()` call (after the
    // lever delay, before any conversion). Dvergr Expanded's seal ritual replaces
    // OnIncinerate and never reaches the coroutine, so rituals never score (invariant 4).
    internal static class OfferingCapture
    {
        // incinerator inventory -> (incinerator, puller session uid), set when the coroutine starts
        private static readonly Dictionary<Inventory, KeyValuePair<Incinerator, long>> Burning =
            new Dictionary<Inventory, KeyValuePair<Incinerator, long>>();

        public static void Apply(Harmony h)
        {
            try
            {
                var incinerate = AccessTools.Method(typeof(Incinerator), "Incinerate");
                var moveNext = incinerate != null ? AccessTools.EnumeratorMoveNext(incinerate) : null;
                if (moveNext == null)
                {
                    BlotPlugin.Log.LogError("Incinerator.Incinerate coroutine not found - offerings will not score.");
                    return;
                }
                h.Patch(incinerate, prefix: new HarmonyMethod(typeof(OfferingCapture), nameof(IncineratePrefix)));
                h.Patch(moveNext, transpiler: new HarmonyMethod(typeof(OfferingCapture), nameof(Transpiler)));
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogError($"Offering capture patch failed - offerings will not score: {ex}");
            }
        }

        // Runs when the coroutine object is created (RPC_RequestIncinerate on the owner).
        private static void IncineratePrefix(Incinerator __instance, long uid)
        {
            try
            {
                var inv = __instance.m_container != null ? __instance.m_container.GetInventory() : null;
                if (inv != null) Burning[inv] = new KeyValuePair<Incinerator, long>(__instance, uid);
            }
            catch { }
        }

        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var getInventory = AccessTools.Method(typeof(Container), nameof(Container.GetInventory));
            var snapshot = AccessTools.Method(typeof(OfferingCapture), nameof(Snapshot));
            bool done = false;
            foreach (var ci in instructions)
            {
                yield return ci;
                if (!done && (ci.opcode == OpCodes.Callvirt || ci.opcode == OpCodes.Call) && ci.operand as MethodInfo == getInventory)
                {
                    // stack: Inventory -> dup, Snapshot(inv), Inventory stays for the original code
                    yield return new CodeInstruction(OpCodes.Dup);
                    yield return new CodeInstruction(OpCodes.Call, snapshot);
                    done = true;
                }
            }
            if (!done) BlotPlugin.Log.LogError("Offering capture: GetInventory call not found in Incinerate - offerings will not score.");
        }

        // The inventory as it is about to burn.
        public static void Snapshot(Inventory inv)
        {
            try
            {
                if (inv == null || !Burning.TryGetValue(inv, out var entry)) return;
                Burning.Remove(inv);
                var inc = entry.Key;
                if (inc == null || inc.m_nview == null || !inc.m_nview.IsValid() || !inc.m_nview.IsOwner()) return;
                if (inc.m_container != null && inc.m_container.IsInUse()) return;   // vanilla aborts this burn

                var items = inv.GetAllItems();
                if (items.Count == 0) return;

                var pkg = new ZPackage();
                pkg.Write(inc.m_nview.GetZDO().m_uid);
                pkg.Write(entry.Value);                          // puller's session uid
                pkg.Write(items.Count);
                foreach (var item in items)
                {
                    var prefab = item.m_dropPrefab != null ? item.m_dropPrefab.name : (item.m_shared?.m_name ?? "");
                    pkg.Write(prefab);
                    pkg.Write(Math.Max(1, item.m_stack));
                    int flags = 0;
                    if (item.m_cheated) flags |= 1;
                    if (item.m_customData != null && item.m_customData.ContainsKey("valcoin")) flags |= 4;
                    pkg.Write(flags);
                }
                Net.ToServer(Net.Offering, pkg);
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogWarning($"Offering snapshot failed: {ex.Message}");
            }
        }
    }
}
