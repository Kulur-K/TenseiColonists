using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using Verse;
using Verse.Grammar;

namespace TenseiColonists;

// Puts the colonist that TenseiArrival prepared into the quest's slate.
public class QuestNode_TenseiPawn : QuestNode
{
	[NoTranslate]
	public SlateRef<string> storeAs;

	// Joiners live in the world until they arrive; site pawns live in their site part instead.
	public SlateRef<bool> passToWorld;

	protected override bool TestRunInt(Slate slate)
	{
		return TenseiArrival.HasPending;
	}

	protected override void RunInt()
	{
		Slate slate = QuestGen.slate;
		Pawn pawn = TenseiArrival.TakePending();
		if (pawn == null)
		{
			return;
		}
		slate.Set(storeAs.GetValue(slate), pawn);
		QuestGen.AddToGeneratedPawns(pawn);
		if (passToWorld.GetValue(slate) && !pawn.IsWorldPawn())
		{
			Find.WorldPawns.PassToWorld(pawn);
		}
	}
}

// Shared part of the two site workers: holds the colonist and shows their name on the world map.
public abstract class SitePartWorker_TenseiBase : SitePartWorker
{
	protected abstract string SlateName { get; }

	protected abstract void PrepareForSite(Pawn pawn, SitePart part);

	public override void Notify_GeneratedByQuestGen(SitePart part, Slate slate, List<Rule> outExtraDescriptionRules, Dictionary<string, string> outExtraDescriptionConstants)
	{
		base.Notify_GeneratedByQuestGen(part, slate, outExtraDescriptionRules, outExtraDescriptionConstants);
		Pawn pawn = slate.Get<Pawn>("tenseiPawn");
		if (pawn == null)
		{
			return;
		}
		PrepareForSite(pawn, part);
		part.things = new ThingOwner<Pawn>(part, oneStackOnly: true);
		part.things.TryAdd(pawn);
		if (pawn.relations != null)
		{
			pawn.relations.everSeenByPlayer = true;
		}
		TaggedString relationInfo = "";
		PawnRelationUtility.TryAppendRelationsWithColonistsInfo(ref relationInfo, pawn);
		outExtraDescriptionRules.Add(new Rule_String("tenseiRelationInfo", relationInfo.Resolve()));
		slate.Set(SlateName, pawn);
	}

	public override string GetPostProcessedThreatLabel(Site site, SitePart sitePart)
	{
		string text = base.GetPostProcessedThreatLabel(site, sitePart);
		if (sitePart.things != null && sitePart.things.Any)
		{
			text = text + ": " + sitePart.things[0].LabelShortCap;
		}
		if (site.HasWorldObjectTimeout)
		{
			text += " (" + "DurationLeft".Translate(site.WorldObjectTimeoutTicksLeft.ToStringTicksToPeriod()) + ")";
		}
		return text;
	}
}

public class SitePartWorker_TenseiRefugee : SitePartWorker_TenseiBase
{
	protected override string SlateName => "refugee";

	protected override void PrepareForSite(Pawn pawn, SitePart part)
	{
		// The site's map generation wounds the pawn until it cannot walk (GenStep_DownedRefugee).
	}

	public override void PostDestroy(SitePart sitePart)
	{
		base.PostDestroy(sitePart);
		if (sitePart.things != null && sitePart.things.Any && sitePart.things[0] is Pawn pawn && !pawn.Dead)
		{
			HealthUtility.HealNonPermanentInjuriesAndRestoreLegs(pawn);
		}
	}
}

public class SitePartWorker_TenseiPrisoner : SitePartWorker_TenseiBase
{
	protected override string SlateName => "prisoner";

	protected override void PrepareForSite(Pawn pawn, SitePart part)
	{
		pawn.guest.SetGuestStatus(part.site.Faction, GuestStatus.Prisoner);
	}
}
