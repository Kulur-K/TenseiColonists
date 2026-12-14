using RimWorld;

namespace TenseiColonists;

[DefOf]
public static class TC_DefOf
{
	public static IncidentDef TC_Wanderer;
	public static IncidentDef TC_WildMan;
	public static IncidentDef TC_DropPod;
	public static QuestScriptDef TC_Quest_Chased;
	public static QuestScriptDef TC_Quest_Prisoner;
	public static QuestScriptDef TC_Quest_Refugee;
	public static ThoughtDef TC_PastLifeMemory;

	static TC_DefOf()
	{
		DefOfHelper.EnsureInitializedInCtor(typeof(TC_DefOf));
	}
}
