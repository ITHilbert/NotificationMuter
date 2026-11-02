using System;
using Mafi;
using Mafi.Collections;
using Mafi.Core.Game;
using Mafi.Core.GameLoop;
using Mafi.Core.Mods;
using Mafi.Core.Prototypes;
using Mafi.Unity.InputControl;
using UnityEngine;

namespace NotificationMuter;

public sealed class NotificationMuterMod : IMod, IDisposable
{
	public ModManifest Manifest { get; }

	public bool IsUiOnly => false;

	public Option<IConfig> ModConfig => Option<IConfig>.None;

	public ModJsonConfig JsonConfig { get; }

	/// <summary>Opens the window. Since game 0.8.8 mods register their own key bindings.</summary>
	internal static KbHandle ToggleShortcut { get; private set; }

	public NotificationMuterMod(ModManifest manifest)
	{
		Manifest = manifest;
		JsonConfig = new ModJsonConfig(this);
	}

	public void RegisterPrototypes(ProtoRegistrator registrator)
	{
	}

	public void RegisterDependencies(DependencyResolverBuilder depBuilder, ProtosDb protosDb, bool gameWasLoaded)
	{
		// [GlobalDependency] classes; the store is saved with the game this way.
		depBuilder.RegisterAllGlobalDependencies(typeof(NotificationMuterMod).Assembly, (Type _) => true);
	}

	public void EarlyInit(DependencyResolver resolver)
	{
	}

	public void Initialize(DependencyResolver resolver, bool gameWasLoaded)
	{
		Tr.Init();
		ToggleShortcut = KbHandleBuilder.Start("NotificationMuter.ToggleWindow", Tr.WindowTitle.Value)
			.SetPrimary(KbModifiers.Shift, KeyCode.F9)
			.Build();
		resolver.Resolve<IShortcutsRegistry>().Add(this, ToggleShortcut);
		// Subscribe before the simulation starts, so no notification slips through.
		resolver.Resolve<NotificationFilter>();
		resolver.Resolve<IGameLoopEvents>().RegisterRendererInitState(this, delegate
		{
			resolver.Resolve<MuterController>();
		});
	}

	public void MigrateJsonConfig(VersionSlim savedVersion, Dict<string, object> savedValues)
	{
	}

	public void Dispose()
	{
	}
}
