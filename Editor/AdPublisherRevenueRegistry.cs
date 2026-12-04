using System;
using System.Collections.Generic;
using com.ktgame.core;

namespace com.ktgame.services.ads.editor
{
	public static class AdPublisherRevenueRegistry
	{
		private static readonly Dictionary<string, Func<RevenueAdSetting>> Providers = new Dictionary<string, Func<RevenueAdSetting>>(StringComparer.Ordinal);

		public static void Register(string publisherId, Func<RevenueAdSetting> resolver)
		{
			if (string.IsNullOrWhiteSpace(publisherId) || resolver == null) return;
			Providers[publisherId] = resolver;
		}

		public static RevenueAdSetting GetSetting(string publisherId)
		{
			if (!string.IsNullOrWhiteSpace(publisherId) && Providers.TryGetValue(publisherId, out var resolver))
			{
				var setting = resolver?.Invoke();
				if (setting != null) return setting;
			}

			return RevenueAdSetting.Instance;
		}
		
		[Obsolete("Use Register(string publisherId, ...) with the id from ktgame-publisher.json.")]
		public static void Register(PublisherType publisher, Func<RevenueAdSetting> resolver) => Register(publisher.ToString(), resolver);

		[Obsolete("Use GetSetting(string publisherId) with the id from ktgame-publisher.json.")]
		public static RevenueAdSetting GetSetting(PublisherType publisher) => GetSetting(publisher.ToString());
	}
}
