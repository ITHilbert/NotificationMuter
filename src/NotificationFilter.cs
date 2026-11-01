using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Core;
using Mafi.Core.Entities;
using Mafi.Core.Notifications;
using Mafi.Core.Prototypes;
using Mafi.Core.Simulation;

namespace NotificationMuter;

/// <summary>
/// One notification (per type and building) seen recently, for the list in the window.
/// </summary>
public sealed class SeenNotification
{
	public string NotificationProtoId;

	public string NotificationName;

	public string Message;

	public IEntity Entity;

	public int EntityId;

	public string EntityProtoId;

	public string EntityTitle;

	public string EntityTypeName;

	public string IconPath;

	public int Count;

	public DateTime LastSeen;

	/// <summary>Alerts the player set up (storage full/empty, train idle). Never muted.</summary>
	public bool IsUserConfigured;
}

/// <summary>
/// Listens to every notification the game adds and removes the muted ones right away.
/// A notification added and removed within the same tick never reaches the UI: no toast, no sound
/// (see AlertsTab.syncNotificationsIncremental).
/// </summary>
[GlobalDependency(RegistrationMode.AsSelf, false, false)]
public sealed class NotificationFilter
{
	private const int MAX_SEEN = 300;

	private const string DEFAULT_ICON = "Assets/Unity/UserInterface/General/Building.svg";

	/// <summary>Notifications the player configured themselves. Muting them makes no sense.</summary>
	private static readonly HashSet<string> USER_CONFIGURED = new HashSet<string>
	{
		IdsCore.Notifications.StorageSupplyTooLow.Value,
		IdsCore.Notifications.StorageSupplyTooHigh.Value,
		IdsCore.Notifications.TrainIsIdleWarning.Value,
		IdsCore.Notifications.TrainIsIdleError.Value,
	};

	private readonly INotificationsManager m_notifications;

	private readonly MuteStore m_store;

	private readonly object m_seenLock = new object();

	private readonly Dictionary<(string, int), SeenNotification> m_seen = new Dictionary<(string, int), SeenNotification>();

	/// <summary>Set from the UI thread, handled on the simulation thread.</summary>
	private volatile bool m_purgeRequested = true;

	private volatile int m_seenVersion;

	public int SeenVersion => m_seenVersion;

	public NotificationFilter(INotificationsManager notifications, ISimLoopEvents simLoopEvents, MuteStore store)
	{
		m_notifications = notifications;
		m_store = store;
		m_notifications.NotificationAdded += onNotificationAdded;
		simLoopEvents.Update.AddNonSaveable(this, simUpdate);
		// When a rule is added, notifications that are already shown have to go as well.
		m_store.RulesChanged += () => m_purgeRequested = true;
	}

	public static bool IsUserConfigured(string notificationProtoId) => USER_CONFIGURED.Contains(notificationProtoId);

	public List<SeenNotification> GetSeen()
	{
		lock (m_seenLock)
		{
			List<SeenNotification> list = new List<SeenNotification>(m_seen.Values);
			list.Sort((a, b) => b.LastSeen.CompareTo(a.LastSeen));
			return list;
		}
	}

	/// <summary>Simulation thread.</summary>
	private void onNotificationAdded(INotification notification)
	{
		try
		{
			SeenNotification seen = record(notification);
			if (!seen.IsUserConfigured && m_store.Match(seen.NotificationProtoId, seen.EntityId, seen.EntityProtoId, countHit: true) != null)
			{
				m_notifications.RemoveNotification(notification.NotificationId);
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[NotificationMuter] Failed to handle notification: " + ex.Message);
		}
	}

	/// <summary>Simulation thread. Removes already present notifications that match a (new) rule.</summary>
	private void simUpdate()
	{
		if (!m_purgeRequested)
		{
			return;
		}
		m_purgeRequested = false;
		try
		{
			foreach (INotification notification in m_notifications.FetchAllNotifications())
			{
				SeenNotification seen = describe(notification);
				if (!seen.IsUserConfigured && m_store.Match(seen.NotificationProtoId, seen.EntityId, seen.EntityProtoId, countHit: false) != null)
				{
					m_notifications.RemoveNotification(notification.NotificationId);
				}
				else
				{
					// Also fills the list with what is active right after loading a save.
					record(notification, countOccurrence: false);
				}
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[NotificationMuter] Failed to clean up notifications: " + ex.Message);
		}
	}

	private SeenNotification record(INotification notification, bool countOccurrence = true)
	{
		SeenNotification described = describe(notification);
		lock (m_seenLock)
		{
			(string, int) key = (described.NotificationProtoId, described.EntityId);
			if (m_seen.TryGetValue(key, out SeenNotification existing))
			{
				existing.Message = described.Message;
				existing.EntityTitle = described.EntityTitle;
				existing.Entity = described.Entity;
				if (countOccurrence)
				{
					existing.Count++;
					existing.LastSeen = DateTime.Now;
				}
				described = existing;
			}
			else
			{
				described.Count = 1;
				described.LastSeen = DateTime.Now;
				m_seen.Add(key, described);
				trim();
			}
			m_seenVersion++;
		}
		return described;
	}

	private void trim()
	{
		if (m_seen.Count <= MAX_SEEN)
		{
			return;
		}
		(string, int) oldestKey = default;
		DateTime oldest = DateTime.MaxValue;
		foreach (KeyValuePair<(string, int), SeenNotification> kv in m_seen)
		{
			if (kv.Value.LastSeen < oldest)
			{
				oldest = kv.Value.LastSeen;
				oldestKey = kv.Key;
			}
		}
		m_seen.Remove(oldestKey);
	}

	private static SeenNotification describe(INotification notification)
	{
		NotificationProto proto = notification.Proto;
		IObjectWithTitle obj = notification.Object.ValueOrNull;
		IEntity entity = obj as IEntity;
		SeenNotification seen = new SeenNotification
		{
			NotificationProtoId = proto.Id.Value,
			NotificationName = cleanName(proto.Strings.Name.TranslatedString),
			Message = safeMessage(notification),
			Entity = entity,
			EntityId = entity?.Id.Value ?? 0,
			EntityProtoId = entity?.Prototype?.Id.Value,
			EntityTitle = obj != null ? obj.GetTitle() : null,
			EntityTypeName = entity?.Prototype?.Strings.Name.TranslatedString,
			IconPath = entity?.Prototype is IProtoWithIcon withIcon && !string.IsNullOrEmpty(withIcon.IconPath) ? withIcon.IconPath : DEFAULT_ICON,
		};
		seen.IsUserConfigured = IsUserConfigured(seen.NotificationProtoId);
		return seen;
	}

	private static string safeMessage(INotification notification)
	{
		try
		{
			return notification.Message.Value;
		}
		catch (Exception)
		{
			return notification.Proto.Strings.Name.TranslatedString;
		}
	}

	/// <summary>"Farm: Could not store all {0} after harvest" -> "Farm: Could not store all … after harvest".</summary>
	private static string cleanName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return "?";
		}
		return System.Text.RegularExpressions.Regex.Replace(name, @"\{[^}]*\}", "…");
	}
}
