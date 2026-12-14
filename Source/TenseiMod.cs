using UnityEngine;
using Verse;

namespace TenseiColonists;

public class TenseiMod : Mod
{
	public static TenseiSettings Settings;

	private readonly SettingsWindow window = new SettingsWindow();

	public TenseiMod(ModContentPack content) : base(content)
	{
		Settings = GetSettings<TenseiSettings>();
		new HarmonyLib.Harmony("klr.TenseiColonists").PatchAll(typeof(TenseiMod).Assembly);
	}

	public override string SettingsCategory() => "Tensei Colonists";

	public override void DoSettingsWindowContents(Rect inRect)
	{
		window.Draw(inRect);
	}

	public override void WriteSettings()
	{
		base.WriteSettings();
		window.OnClosed();
	}
}
