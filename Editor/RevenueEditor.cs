using com.ktgame.core;
using com.ktgame.core.editor;
using Sirenix.OdinInspector;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;

namespace com.ktgame.services.ads.editor
{
    public class RevenueEditor
    {
        [TabGroup("Platform", "Android", SdfIconType.Robot), ShowInInspector, InlineProperty, HideLabel, HideReferenceObjectPicker, EnableGUI]
        private readonly PlatformSettings android;

        [TabGroup("Platform", "iOS", SdfIconType.Apple), ShowInInspector, InlineProperty, HideLabel, HideReferenceObjectPicker, EnableGUI]
        private readonly PlatformSettings ios;

        public RevenueEditor(KTSettingSO settings)
        {
            android = new PlatformSettings(NamedBuildTarget.Android, settings);
            ios = new PlatformSettings(NamedBuildTarget.iOS, settings);
        }

        [InlineProperty, HideReferenceObjectPicker]
        private sealed class PlatformSettings
        {
            private readonly NamedBuildTarget target;
            private readonly KTSettingSO legacy;

            private PublisherDefinition ActivePublisher =>
                PublisherCatalog.Selected(target);

            private RevenueAdSetting Selected => string.IsNullOrEmpty(ActivePublisher?.revenueResource)
                ? AdPublisherRevenueRegistry.GetSetting(ActivePublisher?.id)
                : RevenueAdSetting.LoadPublisherProfile(ActivePublisher.revenueResource);

            internal PlatformSettings(NamedBuildTarget target, KTSettingSO legacy)
            {
                this.target = target;
                this.legacy = legacy;
            }

            private bool Has(string symbol)
            {
                if (DefineSymbolsEditor.HasDefineSymbol(symbol, target)) return true;
                var activeGroup = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
                if (!NamedBuildTarget.FromBuildTargetGroup(activeGroup).Equals(target)) return false;
                var defines = BuildProfile.GetActiveBuildProfile()?.scriptingDefines;
                return defines != null && System.Array.IndexOf(defines, symbol) >= 0;
            }

            [ShowInInspector, DisplayAsString(false), LabelText("Studio settings"), PropertyOrder(-2)]
            private string Studio => target.TargetName + " / " + (ActivePublisher?.displayName ?? "INHOUSE");

            [ShowInInspector, EnumToggleButtons, LabelText("Active SDKs"), PropertyOrder(-1)]
            [InfoBox("Firebase is selected but FIREBASE_ANALYTICS is missing for this platform.", InfoMessageType.Warning, nameof(MissingFirebase))]
            [InfoBox("AppsFlyer is selected but APPSFLYER_ANALYTICS is missing for this platform.", InfoMessageType.Warning, nameof(MissingAppsFlyer))]
            [InfoBox("Adjust is selected but ADJUST_ANALYTICS is missing for this platform.", InfoMessageType.Warning, nameof(MissingAdjust))]
            [DisableIf(nameof(UsesPackagedDefault))]
            private AnalyticsProvider ActiveSDKs
            {
                get => Selected == null ? 0 : Selected.ActiveProviders;
                set
                {
                    var selected = Selected;
                    if (selected == null || UsesPackagedDefault) return;
                    var old = selected.ActiveProviders;
                    if ((value & AnalyticsProvider.Adjust) != 0 && (value & AnalyticsProvider.AppsFlyer) != 0)
                        value &= (old & AnalyticsProvider.AppsFlyer) != 0 ? ~AnalyticsProvider.AppsFlyer : ~AnalyticsProvider.Adjust;
                    if (value == old) return;
                    Undo.RecordObject(selected, "Change active analytics SDKs");
                    selected.ActiveProviders = value;
                    EditorUtility.SetDirty(selected);
                    if (selected == RevenueAdSetting.Instance)
                    {
                        Undo.RecordObject(legacy, "Change INHOUSE analytics SDKs");
                        legacy.AnalyticsProvider = value;
                        EditorUtility.SetDirty(legacy);
                    }
                }
            }

            private bool UsesPackagedDefault => Selected != null && AssetDatabase.GetAssetPath(Selected).StartsWith("Packages/");

            [Button("Create project revenue override"), ShowIf(nameof(UsesPackagedDefault))]
            private void CreateProjectOverride()
            {
                var studio = ActivePublisher;
                var folder = "Assets/Plugins/Ktgame/Settings/com.ktgame.services.ads/Resources";
                System.IO.Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
                var destination = folder + "/" + studio.revenueResource + ".asset";
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(Selected), destination))
                    UnityEngine.Debug.LogError("Could not create revenue settings at " + destination);
            }

            private bool MissingFirebase => (ActiveSDKs & AnalyticsProvider.Firebase) != 0 && !Has("FIREBASE_ANALYTICS");
            private bool MissingAppsFlyer => (ActiveSDKs & AnalyticsProvider.AppsFlyer) != 0 && !Has("APPSFLYER_ANALYTICS");
            private bool MissingAdjust => (ActiveSDKs & AnalyticsProvider.Adjust) != 0 && !Has("ADJUST_ANALYTICS");

            [ShowInInspector, HideLabel, EnableGUI, InlineEditor(InlineEditorObjectFieldModes.CompletelyHidden)]
            [DisableIf(nameof(UsesPackagedDefault))]
            private RevenueAdSetting RevenueProviders => Selected;
        }
    }
}
