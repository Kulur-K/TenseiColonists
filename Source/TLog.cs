using Verse;

namespace TenseiColonists;

internal static class TLog
{
	private const string Prefix = "[Tensei Colonists] ";

	public static void Debug(string text)
	{
		if (Prefs.DevMode)
		{
			Log.Message(Prefix + text);
		}
	}

	public static void Warn(string text) => Log.Warning(Prefix + text);

	public static void Error(string text) => Log.Error(Prefix + text);
}
