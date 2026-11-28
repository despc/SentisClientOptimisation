using System;
using HarmonyLib;
using Sandbox.Game.Entities;
using Sandbox.Game.GUI;
using Sandbox.Game.World;

namespace SentisClientOptimisation
{
    /// <summary>
    /// The HUD's estimated time of a controlled grid's power no longer crashes the client while the grid has no power
    /// distributor.
    ///
    /// <c>MyStatControlledEntityEnergyEstimatedTimeRemaining.Update</c> reads the controlled grid's
    /// <c>GridSystems.ResourceDistributor</c> without a check. A grid gets its distributor when it joins its logical
    /// group and loses it when it leaves one, and the player can already be in control of a just loaded grid before
    /// that: a player's client crashed this way 4 s after joining, 7 ms after a 17 612 PCU base finished loading
    /// (28.11.2026). The game's own stats beside it (power usage, power disrupted) check for it; this one now does the
    /// same: no distributor, the estimate is 0 for that frame. Otherwise the game's update runs.
    /// </summary>
    internal static class HudEnergyGuard
    {
        public static long Skipped;

        private static Action<MyStatBase, float> _setCurrent;

        public static void Patch(Harmony harmony)
        {
            var update = AccessTools.Method(typeof(MyStatControlledEntityEnergyEstimatedTimeRemaining), nameof(MyStatControlledEntityEnergyEstimatedTimeRemaining.Update), Type.EmptyTypes)
                         ?? throw new MissingMethodException(nameof(MyStatControlledEntityEnergyEstimatedTimeRemaining), "Update");
            var setter = AccessTools.PropertySetter(typeof(MyStatBase), nameof(MyStatBase.CurrentValue))
                         ?? throw new MissingMethodException(nameof(MyStatBase), "set_CurrentValue");
            _setCurrent = (Action<MyStatBase, float>)Delegate.CreateDelegate(typeof(Action<MyStatBase, float>), setter);
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(HudEnergyGuard), nameof(Prefix)));
        }

        /// <summary>A controlled grid the estimate cannot be read from: it has no distributor now.</summary>
        public static bool WithoutDistributor(MyCubeGrid grid) => grid != null && grid.GridSystems?.ResourceDistributor == null;

        private static bool Prefix(MyStatBase __instance)
        {
            if (!WithoutDistributor(MySession.Static?.ControlledGrid)) return true;
            _setCurrent(__instance, 0f);
            Skipped++;
            return false;
        }
    }
}
