using System.IO;
using System.Linq;
using com.ktgame.core.editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace com.ktgame.services.ads.editor
{
	internal static class PublisherSymbolCheck
	{
		internal static bool TryGetPublisher(BuildTarget target, out string publisher, out string error)
		{
			var namedTarget = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(target));
			var symbols = PublisherCatalog.EffectiveSymbols(namedTarget)
				.Where(s => s.StartsWith("PUBLISHER_", System.StringComparison.Ordinal))
				.Distinct().OrderBy(s => s, System.StringComparer.Ordinal).ToArray();
			publisher = symbols.Length == 1 ? symbols[0] : null;
			error = symbols.Length > 1
				? $"[Ads] {namedTarget.TargetName}: multiple publishers: {string.Join(", ", symbols)}. Chỉ bật một symbol studio cho target này."
				: null;
			return error == null;
		}

		[InitializeOnLoadMethod]
		private static void RegisterPlayCheck() =>
			EditorApplication.playModeStateChanged += OnPlayModeStateChanged;

		private static void OnPlayModeStateChanged(PlayModeStateChange state)
		{
			if (state != PlayModeStateChange.ExitingEditMode) return;
			if (TryGetPublisher(EditorUserBuildSettings.activeBuildTarget, out _, out var error)) return;
			EditorApplication.isPlaying = false;
			Debug.LogError(error);
		}
	}

	public class BuildPreProcessor : IPreprocessBuildWithReport
	{
		public int callbackOrder => 1;

		private const string PackageName = "com.ktgame.services.ads";

		public void OnPreprocessBuild(BuildReport report)
		{
			var buildTarget = NamedBuildTarget.FromBuildTargetGroup(BuildPipeline.GetBuildTargetGroup(report.summary.platform));
			if (!PublisherSymbolCheck.TryGetPublisher(report.summary.platform, out var publisher, out var error))
				throw new BuildFailedException(error);
			if (publisher != null)
			{
				var studio = PublisherCatalog.All.FirstOrDefault(x => x.symbol == publisher);
				if (studio == null || (!studio.useDefaultAds && string.IsNullOrEmpty(studio.extensionType)))
					throw new BuildFailedException($"{buildTarget.TargetName}: missing package for {publisher}");
				if (!string.IsNullOrEmpty(studio.extensionType))
				{
					var registered = TypeCache.GetTypesWithAttribute<com.ktgame.core.ServiceAttribute>()
						.Where(t => !t.IsAbstract && typeof(IAdPublisherExtension).IsAssignableFrom(t) &&
							((com.ktgame.core.ServiceAttribute)System.Attribute.GetCustomAttribute(t, typeof(com.ktgame.core.ServiceAttribute))).ServiceType == typeof(IAdPublisherExtension)).ToArray();
					if (registered.Length != 1 || registered[0].FullName != studio.extensionType ||
						!registered[0].Assembly.GetName().Name.StartsWith("com.ktgame"))
						throw new BuildFailedException($"{buildTarget.TargetName}: expected one registered {studio.extensionType} for {studio.symbol}");
				}
				if (!string.IsNullOrEmpty(studio.revenueResource) && RevenueAdSetting.LoadPublisherProfile(studio.revenueResource) == null)
					throw new BuildFailedException($"Missing revenue profile {studio.revenueResource} for {studio.symbol}");
			}
			var source = $"Packages/{PackageName}/Runtime/link.xml";
			var folder = $"Assets/Plugins/Ktgame/Settings/{PackageName}";
			var target = $"{folder}/link.xml";

			if (AssetDatabase.LoadAssetAtPath<TextAsset>(source) == null || AssetDatabase.LoadAssetAtPath<TextAsset>(target) != null)
			{
				return;
			}

			EnsureFolder(folder);
			if (!AssetDatabase.CopyAsset(source, target))
			{
				Debug.LogWarning($"[Ads] Could not copy {source} to {target}.");
			}
		}

		private static void EnsureFolder(string path)
		{
			if (AssetDatabase.IsValidFolder(path))
			{
				return;
			}

			var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
			if (!string.IsNullOrEmpty(parent))
			{
				EnsureFolder(parent);
			}

			AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
		}
	}
}
