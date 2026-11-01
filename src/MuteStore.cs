using System;
using System.Collections.Generic;
using Mafi;
using Mafi.Serialization;

namespace NotificationMuter;

public enum MuteScope
{
	/// <summary>Only this one building (entity id).</summary>
	Building = 0,

	/// <summary>All buildings of the same prototype (e.g. all farms).</summary>
	BuildingType = 1,

	/// <summary>Every occurrence of this notification.</summary>
	Everywhere = 2
}

public sealed class MuteRule
{
	public MuteScope Scope;

	public string NotificationProtoId;

	public int EntityId;

	public string EntityProtoId;

	/// <summary>Display text of the notification, kept so the rule stays readable after the building is gone.</summary>
	public string NotificationName;

	/// <summary>Building title (scope Building) or type name (scope BuildingType).</summary>
	public string TargetName;

	/// <summary>How many notifications this rule removed so far.</summary>
	public int SuppressedCount;
}

/// <summary>
/// The mute rules of the current game. Stored in the save file.
/// Read on the simulation thread (when a notification is added), changed on the UI thread, hence the lock.
/// </summary>
[GlobalDependency(RegistrationMode.AsSelf, false, false)]
public sealed class MuteStore
{
	private const int DATA_VERSION = 1;

	private static readonly Action<object, BlobWriter> s_serializeData = (obj, writer) => ((MuteStore)obj).serializeData(writer);

	private static readonly Action<object, BlobReader> s_deserializeData = (obj, reader) => ((MuteStore)obj).deserializeData(reader);

	// Static: the deserializer creates this object without running field initializers.
	private static readonly object s_lock = new object();

	private List<MuteRule> m_rules = new List<MuteRule>();

	/// <summary>Incremented on every change, so the UI knows when to redraw.</summary>
	public int Version { get; private set; }

	/// <summary>Raised whenever a rule is added or removed (on the thread that changed it).</summary>
	public event Action RulesChanged;

	public List<MuteRule> GetRules()
	{
		lock (s_lock)
		{
			return new List<MuteRule>(rules());
		}
	}

	public void Add(MuteRule rule)
	{
		lock (s_lock)
		{
			if (find(rule.Scope, rule.NotificationProtoId, rule.EntityId, rule.EntityProtoId) != null)
			{
				return;
			}
			rules().Add(rule);
			Version++;
		}
		Log.Info($"[NotificationMuter] Muted '{rule.NotificationProtoId}' ({rule.Scope}, {rule.TargetName}).");
		RulesChanged?.Invoke();
	}

	public void Remove(MuteRule rule)
	{
		bool removed;
		lock (s_lock)
		{
			removed = rules().Remove(rule);
			if (removed)
			{
				Version++;
			}
		}
		if (removed)
		{
			Log.Info($"[NotificationMuter] Unmuted '{rule.NotificationProtoId}' ({rule.Scope}, {rule.TargetName}).");
			RulesChanged?.Invoke();
		}
	}

	/// <summary>
	/// Returns the rule that mutes the given notification, or null. Counts the hit when <paramref name="countHit"/> is set.
	/// </summary>
	public MuteRule Match(string notificationProtoId, int entityId, string entityProtoId, bool countHit)
	{
		lock (s_lock)
		{
			MuteRule rule = find(MuteScope.Building, notificationProtoId, entityId, entityProtoId)
				?? find(MuteScope.BuildingType, notificationProtoId, entityId, entityProtoId)
				?? find(MuteScope.Everywhere, notificationProtoId, entityId, entityProtoId);
			if (rule != null && countHit)
			{
				rule.SuppressedCount++;
				Version++;
			}
			return rule;
		}
	}

	private MuteRule find(MuteScope scope, string notificationProtoId, int entityId, string entityProtoId)
	{
		foreach (MuteRule r in rules())
		{
			if (r.Scope != scope || r.NotificationProtoId != notificationProtoId)
			{
				continue;
			}
			switch (scope)
			{
				case MuteScope.Building when entityId != 0 && r.EntityId == entityId:
				case MuteScope.BuildingType when entityProtoId != null && r.EntityProtoId == entityProtoId:
				case MuteScope.Everywhere:
					return r;
			}
		}
		return null;
	}

	private List<MuteRule> rules()
	{
		// The field is null when the object was created by the deserializer.
		return m_rules ??= new List<MuteRule>();
	}

	public static void Serialize(MuteStore value, BlobWriter writer)
	{
		if (writer.TryStartClassSerialization(value))
		{
			writer.EnqueueDataSerialization(value, s_serializeData);
		}
	}

	public static MuteStore Deserialize(BlobReader reader)
	{
		if (reader.TryStartClassDeserialization(out MuteStore obj, (Func<BlobReader, Type, MuteStore>)null, (Func<BlobReader, string, MuteStore>)null, nullObjIsOk: false))
		{
			reader.EnqueueDataDeserialization(obj, s_deserializeData);
		}
		return obj;
	}

	private void serializeData(BlobWriter writer)
	{
		List<MuteRule> list = GetRules();
		writer.WriteInt(DATA_VERSION);
		writer.WriteInt(list.Count);
		foreach (MuteRule r in list)
		{
			writer.WriteInt((int)r.Scope);
			writer.WriteString(r.NotificationProtoId ?? "");
			writer.WriteInt(r.EntityId);
			writer.WriteString(r.EntityProtoId ?? "");
			writer.WriteString(r.NotificationName ?? "");
			writer.WriteString(r.TargetName ?? "");
			writer.WriteInt(r.SuppressedCount);
		}
	}

	private void deserializeData(BlobReader reader)
	{
		List<MuteRule> list = new List<MuteRule>();
		try
		{
			int version = reader.ReadInt();
			if (version != DATA_VERSION)
			{
				Log.Warning($"[NotificationMuter] Unknown data version {version}, rules ignored.");
			}
			else
			{
				int count = reader.ReadInt();
				for (int i = 0; i < count; i++)
				{
					list.Add(new MuteRule
					{
						Scope = (MuteScope)reader.ReadInt(),
						NotificationProtoId = reader.ReadString(),
						EntityId = reader.ReadInt(),
						EntityProtoId = reader.ReadString(),
						NotificationName = reader.ReadString(),
						TargetName = reader.ReadString(),
						SuppressedCount = reader.ReadInt(),
					});
				}
				Log.Info($"[NotificationMuter] Loaded {count} mute rule(s) from the save.");
			}
		}
		catch (Exception ex)
		{
			Log.Warning("[NotificationMuter] Could not read mute rules: " + ex.Message);
			list.Clear();
		}
		lock (s_lock)
		{
			m_rules = list;
			Version++;
		}
	}
}
