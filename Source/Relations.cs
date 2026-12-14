using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace TenseiColonists;

// Relations travel between worlds as "defName|soulId". They are recreated only when both colonists are
// in this world, so nobody ends up married to a stranger who happens to share an old pawn id.
internal static class Relations
{
	private static readonly HashSet<string> Portable = new HashSet<string> { "Parent", "Spouse", "Fiance", "Lover", "ExSpouse", "ExLover" };

	public static bool IsPortable(PawnRelationDef def) => def != null && Portable.Contains(def.defName);

	public static bool IsPortable(string defName) => Portable.Contains(defName);

	public static bool IsInherited(string defName, InheritProfile profile)
	{
		return defName == "Parent" ? profile.Family : profile.Romance;
	}

	private static bool TryParse(string entry, out PawnRelationDef def, out string otherSoul)
	{
		def = null;
		otherSoul = null;
		int bar = entry?.IndexOf('|') ?? -1;
		if (bar <= 0)
		{
			return false;
		}
		def = DefDatabase<PawnRelationDef>.GetNamedSilentFail(entry.Substring(0, bar));
		otherSoul = entry.Substring(bar + 1);
		return def != null && !otherSoul.NullOrEmpty();
	}

	// Links the arriving pawn with colonists of earlier lives who are already in this world, in both
	// directions: the relations this pawn remembers, and those remembered by the others about this pawn.
	public static void Apply(Pawn pawn, SoulInfo info, InheritProfile profile)
	{
		if (pawn.relations == null)
		{
			return;
		}
		Dictionary<string, Pawn> present = TenseiWorld.PawnsBySoul();
		foreach (string entry in info.relations)
		{
			if (TryParse(entry, out PawnRelationDef def, out string otherSoul) && IsInherited(def.defName, profile) && present.TryGetValue(otherSoul, out Pawn other))
			{
				Link(pawn, def, other);
			}
		}
		foreach (SoulInfo otherInfo in SoulArchive.Souls)
		{
			if (otherInfo.soulId == info.soulId || !present.TryGetValue(otherInfo.soulId, out Pawn other))
			{
				continue;
			}
			foreach (string entry in otherInfo.relations)
			{
				if (TryParse(entry, out PawnRelationDef def, out string target) && target == info.soulId && IsInherited(def.defName, profile))
				{
					Link(other, def, pawn);
				}
			}
		}
	}

	private static void Link(Pawn from, PawnRelationDef def, Pawn to)
	{
		if (from == to || from.relations == null || to.relations == null || from.relations.DirectRelationExists(def, to))
		{
			return;
		}
		if (def.reflexive && to.relations.DirectRelationExists(def, from))
		{
			return;
		}
		from.relations.AddDirectRelation(def, to);
		TLog.Debug(from.LabelShort + " -> " + def.defName + " -> " + to.LabelShort);
	}
}
