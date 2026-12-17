using System;
using com.ktgame.ads.core;
using com.ktgame.core;
using com.ktgame.core.di;
using com.ktgame.services.appsflyer;
using com.ktgame.services.remote_config;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace com.ktgame.services.ads
{
	[Service(typeof(IAdService))]
	public class AdService : MonoBehaviour, IAdService
	{
		[Inject] private IRemoteConfigService _remoteConfigService;

		private AdsRuntime _runtime;
		private IAdsRemovedProvider _adsRemoved;
		private IAdBlocker _blocker;
		private IAdPauseHandler _pause;

		public int Priority => 2;
		public bool Initialized { get; set; }

		public AdsRuntime Runtime => _runtime;
		public IAdAdapter Ad => _runtime != null ? _runtime.Ad : null;
		public IAdAdapter AdBackFill => _runtime != null ? _runtime.AdBackFill : null;
		public IAdPublisherExtension PublisherExtension => _runtime != null ? _runtime.PublisherExtension : DefaultAdPublisherExtension.Instance;
		public IAdFlow Flow => _runtime != null ? _runtime.Flow : null;
		public bool AdsStarted => _runtime != null && _runtime.AdsStarted;
		public bool IsConsentBusy => _runtime == null || _runtime.IsConsentBusy;
		public bool CanRequestAds => _runtime != null && _runtime.CanRequestAds;
		public bool IsPrivacyOptionsRequired => _runtime != null && _runtime.IsPrivacyOptionsRequired;

		public async UniTask OnInitialize(IArchitecture architecture)
		{
			var existing = GetComponent<AdsRuntime>();
			_runtime = existing != null ? existing : gameObject.AddComponent<AdsRuntime>();

			await _runtime.InitializeAsync(new AdsOptions
			{
				Config = new KtgameAdConfigSource(() => _remoteConfigService ?? architecture?.GetService<IRemoteConfigService>()),
				UserType = new KtgameUserTypeSource(),
				AdsRemoved = _adsRemoved,
				Blocker = _blocker,
				Pause = _pause,
			});

			Initialized = true;
		}

		public void ShowPrivacyOptionsForm(Action<string> onComplete = null)
		{
			if (_runtime == null)
			{
				onComplete?.Invoke("AdService not initialized");
				return;
			}

			_runtime.ShowPrivacyOptionsForm(onComplete);
		}

		public void ConfigureHost(IAdsRemovedProvider adsRemoved, IAdBlocker blocker, IAdPauseHandler pause = null)
		{
			_adsRemoved = adsRemoved;
			_blocker = blocker;
			_pause = pause;
			var options = _runtime != null ? _runtime.Options : null;
			if (options == null) return;
			options.AdsRemoved = adsRemoved;
			options.Blocker = blocker;
			options.Pause = pause;
		}

		public void ResetConsentForDebug() => _runtime?.ResetConsentForDebug();

		public void SetPause(bool pause) => _runtime?.SetPause(pause);

		public void TrackRewardedOffer(AdPlacement placement) => _runtime?.TrackRewardedOffer(placement);
	}

	internal sealed class KtgameAdConfigSource : IAdConfigSource
	{
		private readonly Func<IRemoteConfigService> _resolve;

		public KtgameAdConfigSource(Func<IRemoteConfigService> resolve)
		{
			_resolve = resolve;
		}

		public string Get(string key) => _resolve?.Invoke()?.GetValue(key)?.String;
	}

	internal sealed class KtgameUserTypeSource : IUserTypeSource
	{
		public bool IsOrganic => !VariableDefineService.HasConversionData || VariableDefineService.IsOrganicUser;
	}
}
