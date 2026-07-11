using System;
using XRL;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal enum AutopilotFeature
    {
        GameplayCommand,
        ReactiveReload,
        AutoCharge,
        TidyPack,
        AutoexploreHostileFilter,
        AutoexplorePreparation,
        Autoget,
        DisplayMarkers,
        TradeScreenActions,
        LocalWiki,
        Psychometry,
        CookingHints,
        LocationNoteWrite,
        ImportantTargetObservation,
        Configuration,
        Diagnostic,
        Cleanup
    }

    internal enum AutopilotFeaturePolicy
    {
        Gameplay,
        Recovery
    }

    internal static class AutopilotFeatureGate
    {
        public static bool OptionsReady
        {
            get
            {
                try
                {
                    return Options.Bag != null;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool IsMasterEnabled
        {
            get
            {
                if (!OptionsReady)
                {
                    return false;
                }
                try
                {
                    return Options.GetOption(AutopilotOption.Enabled, "No").EqualsNoCase("Yes");
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool CanInitializeRuntime()
        {
            return OptionsReady && IsMasterEnabled;
        }

        public static bool CanRun(
            AutopilotFeature feature,
            GameObject actor,
            bool featureEnabled = true)
        {
            bool actorIsPlayer = false;
            try
            {
                actorIsPlayer = actor != null && actor.IsPlayer();
            }
            catch
            {
            }
            return Evaluate(
                GetPolicy(feature),
                OptionsReady,
                IsMasterEnabled,
                actorIsPlayer,
                featureEnabled);
        }

        internal static bool Evaluate(
            AutopilotFeaturePolicy policy,
            bool optionsReady,
            bool masterEnabled,
            bool actorIsPlayer,
            bool featureEnabled)
        {
            if (!optionsReady || !actorIsPlayer || !featureEnabled)
            {
                return false;
            }
            return policy == AutopilotFeaturePolicy.Recovery || masterEnabled;
        }

        internal static AutopilotFeaturePolicy GetPolicy(AutopilotFeature feature)
        {
            switch (feature)
            {
                case AutopilotFeature.Configuration:
                case AutopilotFeature.Diagnostic:
                case AutopilotFeature.Cleanup:
                    return AutopilotFeaturePolicy.Recovery;
                default:
                    return AutopilotFeaturePolicy.Gameplay;
            }
        }
    }
}
