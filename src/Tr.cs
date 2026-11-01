using System;
using Mafi.Localization;

namespace NotificationMuter;

/// <summary>
/// Texts in German and English. German is used when the game runs in German, English otherwise.
/// </summary>
public static class Tr
{
	private static bool s_german;

	public static void Init()
	{
		try
		{
			string file = LocalizationManager.CurrentLangInfo.FileName ?? "";
			s_german = file.StartsWith("de", StringComparison.OrdinalIgnoreCase);
		}
		catch (Exception)
		{
			s_german = false;
		}
	}

	private static LocStrFormatted t(string de, string en) => new LocStrFormatted(s_german ? de : en);

	private static string s(string de, string en) => s_german ? de : en;

	public static LocStrFormatted WindowTitle => t("Meldungen stummschalten", "Mute notifications");
	public static LocStrFormatted Intro => t(
		"Hier stehen die Meldungen, die zuletzt aufgetreten sind. Schalte sie für ein Gebäude, für alle Gebäude dieses Typs oder überall stumm. " +
		"Stummgeschaltete Meldungen erscheinen nicht mehr – kein Hinweis, kein Ton. Selbst eingestellte Alarme (Lager voll/leer, Zug im Leerlauf) bleiben immer aktiv.",
		"These are the notifications that appeared recently. Mute them for one building, for all buildings of this type, or everywhere. " +
		"Muted notifications no longer show up – no toast, no sound. Alerts you set up yourself (storage full/empty, train idle) always stay active.");
	public static LocStrFormatted TabRecent => t("Letzte Meldungen", "Recent notifications");
	public static LocStrFormatted TabMuted => t("Stummgeschaltet", "Muted");
	public static LocStrFormatted FilterPlaceholder => t("<i>Meldung oder Gebäude filtern…</i>", "<i>Filter by notification or building…</i>");
	public static LocStrFormatted HideMuted => t("Stummgeschaltete ausblenden", "Hide muted");

	public static LocStrFormatted MuteBuilding => t("Dieses Gebäude", "This building");
	public static LocStrFormatted MuteType => t("Alle dieses Typs", "All of this type");
	public static LocStrFormatted MuteEverywhere => t("Überall", "Everywhere");
	public static LocStrFormatted MuteBuildingTooltip => t("Diese Meldung nur für dieses eine Gebäude stummschalten.", "Mute this notification for this building only.");
	public static LocStrFormatted MuteTypeTooltip(string type) => new LocStrFormatted(s($"Diese Meldung für alle Gebäude vom Typ „{type}“ stummschalten.", $"Mute this notification for all \"{type}\" buildings."));
	public static LocStrFormatted MuteEverywhereTooltip => t("Diese Meldung überall stummschalten, egal von welchem Gebäude.", "Mute this notification everywhere, for every building.");
	public static LocStrFormatted Unmute => t("Wieder aktivieren", "Unmute");
	public static LocStrFormatted GoToTooltip => t("Klicken: zum Gebäude springen", "Click: fly to the building");

	public static LocStrFormatted UserConfigured => t("<i>selbst eingestellt – nicht stummschaltbar</i>", "<i>set up by you – cannot be muted</i>");
	public static LocStrFormatted IsMuted(string scope) => new LocStrFormatted(s($"<color=#9a9a9a>stumm ({scope})</color>", $"<color=#9a9a9a>muted ({scope})</color>"));
	public static LocStrFormatted NoRecent => t("Seit dem Laden ist noch keine Meldung aufgetreten.", "No notification has appeared since the game was loaded.");
	public static LocStrFormatted NoRules => t("Noch nichts stummgeschaltet.", "Nothing muted yet.");

	public static string Seen(int count, DateTime last) => s($"{count}× · zuletzt {last:HH:mm}", $"{count}× · last {last:HH:mm}");
	public static string Suppressed(int count) => s($"{count}× unterdrückt", $"{count}× suppressed");
	public static string NoBuilding => s("(kein Gebäude)", "(no building)");

	public static string ScopeName(MuteScope scope, string target) => scope switch
	{
		MuteScope.Building => s($"nur „{target}“", $"only \"{target}\""),
		MuteScope.BuildingType => s($"alle „{target}“", $"all \"{target}\""),
		_ => s("überall", "everywhere"),
	};

	public static string ScopeShort(MuteScope scope) => scope switch
	{
		MuteScope.Building => s("Gebäude", "building"),
		MuteScope.BuildingType => s("Typ", "type"),
		_ => s("überall", "everywhere"),
	};
}
