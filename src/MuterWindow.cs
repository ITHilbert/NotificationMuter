using System;
using System.Collections.Generic;
using System.Globalization;
using Mafi;
using Mafi.Core.Entities;
using Mafi.Localization;
using Mafi.Unity.Camera;
using Mafi.Unity.Ui;
using Mafi.Unity.UiToolkit.Component;
using Mafi.Unity.UiToolkit.Library;
using Button = Mafi.Unity.UiToolkit.Library.Button;
using Column = Mafi.Unity.UiToolkit.Library.Column;
using Label = Mafi.Unity.UiToolkit.Library.Label;

namespace NotificationMuter;

[GlobalDependency(RegistrationMode.AsSelf, false, false)]
public sealed class MuterWindow : Window
{
	private const int ICON_SIZE = 32;

	private static readonly ColorRgba ROW_ALT_BG = ColorRgba.Black.SetA(45);

	private static readonly ColorRgba MUTED = new ColorRgba(0x9A9A9A);

	private readonly MuteStore m_store;

	private readonly NotificationFilter m_filter;

	private readonly CameraController m_camera;

	private readonly InspectorsManager m_inspectors;

	private readonly TabContainer m_tabs;

	private readonly Column m_recentRows = new Column().AlignItemsStretch();

	private readonly Column m_mutedRows = new Column().AlignItemsStretch();

	private readonly TextField m_search = new TextField();

	private bool m_hideMuted = true;

	private int m_lastStoreVersion = -1;

	private int m_lastSeenVersion = -1;

	private float m_lastRebuild;

	public MuterWindow(MuteStore store, NotificationFilter filter, CameraController camera, InspectorsManager inspectors)
		: base(Tr.WindowTitle)
	{
		m_store = store;
		m_filter = filter;
		m_camera = camera;
		m_inspectors = inspectors;

		WindowSize(new Px(900f), new Px(700f));
		MakeMovableAndEnablePositionSaving();
		EnablePinning();

		m_search.CharLimit(80).Placeholder(Tr.FilterPlaceholder).FlexGrow(1f).MinWidth(200.px())
			.OnValueChanged(_ => Rebuild());

		Row controls = new Row(2.pt()).AlignItemsCenter();
		controls.Add(m_search);
		controls.Add(new Toggle(standalone: true).Value(m_hideMuted).OnValueChanged(v =>
		{
			m_hideMuted = v;
			Rebuild();
		}));
		controls.Add(new Label(Tr.HideMuted));

		Panel top = new Panel(noBolts: true).ReducedPadding().BodyGap(2.pt()).AlignSelfStretch();
		top.Body.Add(new Label(Tr.Intro));
		top.Body.Add(controls);
		Body.Add(top);

		m_tabs = new TabContainer();
		m_tabs.Add(Tr.TabRecent, m_recentRows);
		m_tabs.Add(Tr.TabMuted, m_mutedRows);
		m_tabs.OnTabActivate(Rebuild);
		Body.Add(m_tabs);
	}

	/// <summary>Called every frame while the window is open; redraws when new notifications came in or rules changed.</summary>
	public void RebuildIfChanged()
	{
		if (m_store.Version != m_lastStoreVersion)
		{
			Rebuild();
		}
		else if (m_filter.SeenVersion != m_lastSeenVersion && UnityEngine.Time.realtimeSinceStartup - m_lastRebuild > 2f)
		{
			// New notifications: redraw at most every 2 s, otherwise the list jumps while scrolling.
			Rebuild();
		}
	}

	public void Rebuild()
	{
		m_lastStoreVersion = m_store.Version;
		m_lastSeenVersion = m_filter.SeenVersion;
		m_lastRebuild = UnityEngine.Time.realtimeSinceStartup;
		List<MuteRule> rules = m_store.GetRules();
		if (m_tabs.ActiveTabIndex.GetValueOrDefault() == 1)
		{
			rebuildMuted(rules);
		}
		else
		{
			rebuildRecent();
		}
	}

	// ---------------------------------------------------------------- Recent notifications

	private void rebuildRecent()
	{
		string search = m_search.GetText()?.Trim() ?? "";
		m_recentRows.Clear();
		int index = 0;
		foreach (SeenNotification n in m_filter.GetSeen())
		{
			MuteRule rule = n.IsUserConfigured ? null : m_store.Match(n.NotificationProtoId, n.EntityId, n.EntityProtoId, countHit: false);
			if (m_hideMuted && rule != null)
			{
				continue;
			}
			if (search.Length > 0 && !contains(n.Message, search) && !contains(n.EntityTitle, search) && !contains(n.EntityTypeName, search))
			{
				continue;
			}
			m_recentRows.Add(recentRow(n, rule, index++));
		}
		if (index == 0)
		{
			m_recentRows.Add(new Label(Tr.NoRecent).FontItalic().Padding(3.pt()));
		}
	}

	private UiComponent recentRow(SeenNotification n, MuteRule rule, int index)
	{
		Row row = new Row(3.pt()).AlignItemsCenter().Padding(1.pt(), 2.pt());
		if (index % 2 == 1)
		{
			row.Background(ROW_ALT_BG);
		}

		Row info = new Row(3.pt()).AlignItemsCenter().FlexGrow(1f).MinWidth(0.px());
		info.Add(new Icon(n.IconPath).Size(ICON_SIZE.px()).NoShrink());
		Column text = new Column().FlexGrow(1f).MinWidth(0.px());
		text.Add(new Label(new LocStrFormatted(n.Message)).FontBold());
		string building = n.EntityTitle ?? Tr.NoBuilding;
		text.Add(new Label(new LocStrFormatted($"{building} · {Tr.Seen(n.Count, n.LastSeen)}")).Color(MUTED).FontSize(11));
		info.Add(text);
		if (n.Entity != null)
		{
			info.Tooltip(Tr.GoToTooltip);
			info.OnClick(() => goTo(n.Entity));
		}
		row.Add(info);

		if (n.IsUserConfigured)
		{
			row.Add(new Label(Tr.UserConfigured).NoShrink());
		}
		else if (rule != null)
		{
			row.Add(new Label(Tr.IsMuted(Tr.ScopeShort(rule.Scope))).NoShrink());
			row.Add(new ButtonText(Button.General, Tr.Unmute, () => m_store.Remove(rule)).NoShrink());
		}
		else
		{
			if (n.EntityId != 0)
			{
				row.Add(new ButtonText(Button.General, Tr.MuteBuilding, () => mute(n, MuteScope.Building))
					.Tooltip(Tr.MuteBuildingTooltip).NoShrink());
			}
			if (n.EntityProtoId != null)
			{
				row.Add(new ButtonText(Button.General, Tr.MuteType, () => mute(n, MuteScope.BuildingType))
					.Tooltip(Tr.MuteTypeTooltip(n.EntityTypeName)).NoShrink());
			}
			row.Add(new ButtonText(Button.Danger, Tr.MuteEverywhere, () => mute(n, MuteScope.Everywhere))
				.Tooltip(Tr.MuteEverywhereTooltip).NoShrink());
		}
		return row;
	}

	private void mute(SeenNotification n, MuteScope scope)
	{
		m_store.Add(new MuteRule
		{
			Scope = scope,
			NotificationProtoId = n.NotificationProtoId,
			EntityId = scope == MuteScope.Building ? n.EntityId : 0,
			EntityProtoId = scope == MuteScope.BuildingType ? n.EntityProtoId : null,
			NotificationName = n.NotificationName,
			TargetName = scope switch
			{
				MuteScope.Building => n.EntityTitle,
				MuteScope.BuildingType => n.EntityTypeName,
				_ => null,
			},
		});
	}

	// ---------------------------------------------------------------- Muted rules

	private void rebuildMuted(List<MuteRule> rules)
	{
		string search = m_search.GetText()?.Trim() ?? "";
		m_mutedRows.Clear();
		int index = 0;
		foreach (MuteRule rule in rules)
		{
			if (search.Length > 0 && !contains(rule.NotificationName, search) && !contains(rule.TargetName, search))
			{
				continue;
			}
			Row row = new Row(3.pt()).AlignItemsCenter().Padding(2.pt());
			if (index++ % 2 == 1)
			{
				row.Background(ROW_ALT_BG);
			}
			Column text = new Column().FlexGrow(1f).MinWidth(0.px());
			text.Add(new Label(new LocStrFormatted(rule.NotificationName)).FontBold());
			text.Add(new Label(new LocStrFormatted($"{Tr.ScopeName(rule.Scope, rule.TargetName)} · {Tr.Suppressed(rule.SuppressedCount)}")).Color(MUTED).FontSize(11));
			row.Add(text);
			row.Add(new ButtonText(Button.Primary, Tr.Unmute, () => m_store.Remove(rule)).NoShrink());
			m_mutedRows.Add(row);
		}
		if (index == 0)
		{
			m_mutedRows.Add(new Label(Tr.NoRules).FontItalic().Padding(3.pt()));
		}
	}

	// ---------------------------------------------------------------- Helpers

	private void goTo(IEntity entity)
	{
		if (entity.IsDestroyed)
		{
			return;
		}
		if (!IsPinned)
		{
			Close();
		}
		if (entity is IEntityWithPosition withPosition)
		{
			m_camera.PanTo(withPosition.Position2f);
		}
		m_inspectors.TryActivateFor(entity);
	}

	private static bool contains(string value, string search)
	{
		return value != null && LocalizationManager.CurrentCultureInfo.CompareInfo.IndexOf(value, search, CompareOptions.IgnoreCase) >= 0;
	}
}
