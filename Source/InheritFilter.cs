using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace TenseiColonists;

// Resets the parts of an arriving pawn that the player chose not to inherit.
internal static class InheritFilter
{
	private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

	public static void Apply(Pawn pawn, InheritProfile profile, bool savedWithRjwSexperience)
	{
		if (pawn == null)
		{
			return;
		}
		// Backstory and traits first: skill generation depends on both.
		if (!profile.FirstName || !profile.NickName || !profile.LastName)
		{
			Run("name", () => ResetName(pawn, profile));
		}
		if (!profile.JobTitle && pawn.story != null)
		{
			pawn.story.title = null; // back to the title of the backstory
		}
		if (!profile.Backstory)
		{
			Run("backstory", () => ResetBackstory(pawn));
		}
		if (!profile.Traits)
		{
			Run("traits", () => ResetTraits(pawn));
		}
		if (!profile.Skills || !profile.Passions)
		{
			Run("skills", () => ResetSkills(pawn, profile.Skills, profile.Passions));
		}
		if (!profile.Xenogenes)
		{
			Run("xenogenes", () => ResetXenogenes(pawn));
		}
		if (!profile.Health || !profile.Implants)
		{
			Run("health", () => ResetHealth(pawn, profile.Health, profile.Implants));
		}
		// After the genes: they decide which heads, bodies and hair are allowed.
		if (!profile.Appearance)
		{
			Run("appearance", () => ResetAppearance(pawn));
		}
		if (!profile.Gear)
		{
			Run("gear", () => ResetGear(pawn));
		}
		if (!profile.Memories)
		{
			Run("memories", () => ResetMemories(pawn));
		}
		if (!profile.Records)
		{
			Run("records", () => ResetRecords(pawn));
		}
		if (!profile.Psychic)
		{
			Run("psychic", () => ResetPsychic(pawn));
		}
		// Always reset: animal bonds point at animals of the old world, work priorities / schedules were tuned
		// for a colony that is not this one, and needs / mental state belong to the moment the game was saved.
		Run("needs", () => ResetNeeds(pawn));
		Run("mental state", () => ResetMentalState(pawn));
		Run("animal bonds", () => RemoveAnimalBonds(pawn));
		Run("work settings", () => ResetWorkAndSchedule(pawn));
		// RJW Sexperience grants the virgin trait only when it generates a pawn, never on load. Add it here when
		// the colonist has no sex history to its name: after a record/trait reset, or when it was saved without that mod.
		if (!profile.Records || !profile.Traits || !savedWithRjwSexperience)
		{
			Run("virgin trait", () => EnsureVirginTrait(pawn));
		}
	}

	// The saved ideoligion belongs to the old world, so every arrival pattern gets one of this world:
	// the player's primary ideoligion, unless that option is off, which leaves it to whatever the game does with the saved data.
	public static void AssignIdeology(Pawn pawn, InheritProfile profile)
	{
		if (!ModsConfig.IdeologyActive || pawn.ideo == null || Find.IdeoManager == null)
		{
			return;
		}
		if (!profile.IdeologyMatchPlayer)
		{
			return;
		}
		Ideo ideo = Faction.OfPlayer?.ideos?.PrimaryIdeo;
		if (ideo != null)
		{
			pawn.ideo.SetIdeo(ideo);
		}
	}

	private static void EnsureVirginTrait(Pawn pawn)
	{
		Type traitHandler = FindType("RJWSexperience.Virginity.TraitHandler");
		Type pawnExtensions = FindType("RJWSexperience.PawnExtensions");
		if (traitHandler == null || pawnExtensions == null || pawn.story?.traits == null || pawn.records == null)
		{
			return;
		}
		if (pawn.story.traits.allTraits.Any((Trait t) => t.def.defName == "Virgin"))
		{
			return;
		}
		MethodInfo isVirgin = pawnExtensions.GetMethod("IsVirgin", new Type[1] { typeof(Pawn) });
		MethodInfo addVirginTrait = traitHandler.GetMethod("AddVirginTrait", new Type[1] { typeof(Pawn) });
		if (isVirgin != null && addVirginTrait != null && (bool)isVirgin.Invoke(null, new object[1] { pawn }))
		{
			addVirginTrait.Invoke(null, new object[1] { pawn });
		}
	}

	private static Type FindType(string fullName)
	{
		return AppDomain.CurrentDomain.GetAssemblies().Select((Assembly a) => a.GetType(fullName, throwOnError: false)).FirstOrDefault((Type t) => t != null);
	}

	// Kill counts, tended patients, time as colonist and the other experience counters.
	private static void ResetRecords(Pawn pawn)
	{
		if (pawn.records == null)
		{
			return;
		}
		foreach (RecordDef item in DefDatabase<RecordDef>.AllDefsListForReading)
		{
			float value = pawn.records.GetValue(item);
			if (value != 0f)
			{
				pawn.records.AddTo(item, 0f - value);
			}
		}
	}

	private static void Run(string label, Action action)
	{
		try
		{
			action();
			TLog.Debug("Reset (not inherited): " + label);
		}
		catch (Exception ex)
		{
			TLog.Error("Failed to reset " + label + ": " + ex);
		}
	}

	private static PawnGenerationRequest MakeRequest(Pawn pawn)
	{
		return new PawnGenerationRequest(pawn.kindDef ?? PawnKindDefOf.Colonist, pawn.Faction);
	}

	private static void CallGenerator(string methodName, Pawn pawn)
	{
		MethodInfo method = typeof(PawnGenerator).GetMethod(methodName, PrivateStatic);
		if (method == null)
		{
			throw new MissingMethodException("PawnGenerator." + methodName);
		}
		method.Invoke(null, new object[2] { pawn, MakeRequest(pawn) });
	}

	private static void ResetTraits(Pawn pawn)
	{
		if (pawn.story?.traits == null)
		{
			return;
		}
		// Traits granted by genes belong to the xenotype, not to the pawn's history.
		foreach (Trait item in pawn.story.traits.allTraits.Where((Trait t) => t.sourceGene == null).ToList())
		{
			pawn.story.traits.RemoveTrait(item, true);
		}
		CallGenerator("GenerateTraits", pawn);
	}

	internal static void RegenerateSkills(Pawn pawn)
	{
		Run("skills", () => ResetSkills(pawn, keepLevels: false, keepPassions: false));
	}

	// The game generates levels and passions together; whatever is kept is put back afterwards.
	private static void ResetSkills(Pawn pawn, bool keepLevels, bool keepPassions)
	{
		if (pawn.skills == null)
		{
			return;
		}
		var saved = pawn.skills.skills.Select((SkillRecord r) => (r.def, r.levelInt, r.xpSinceLastLevel, r.passion)).ToList();
		CallGenerator("GenerateSkills", pawn);
		foreach (var old in saved)
		{
			SkillRecord record = pawn.skills.GetSkill(old.def);
			if (record == null)
			{
				continue;
			}
			if (keepLevels)
			{
				record.levelInt = old.levelInt;
				record.xpSinceLastLevel = old.xpSinceLastLevel;
			}
			if (keepPassions)
			{
				record.passion = old.passion;
			}
		}
		pawn.skills.DirtyAptitudes();
	}

	private static void ResetHealth(Pawn pawn, bool keepHealth, bool keepImplants)
	{
		if (pawn.health?.hediffSet == null)
		{
			return;
		}
		foreach (Hediff item in pawn.health.hediffSet.hediffs.Where(IsPersonalHistory).ToList())
		{
			bool implant = IsImplant(item);
			if (implant ? !keepImplants : !keepHealth)
			{
				pawn.health.RemoveHediff(item);
			}
		}
		if (!keepHealth)
		{
			ResetDrugNeeds(pawn);
		}
	}

	// Prosthetics, bionics and implants: what was built into the body rather than happened to it.
	private static bool IsImplant(Hediff h)
	{
		return h is Hediff_AddedPart || h is Hediff_Implant || h.def.countsAsAddedPartOrImplant;
	}

	// Name parts that are switched off are taken from a freshly generated name.
	private static void ResetName(Pawn pawn, InheritProfile profile)
	{
		if (!(pawn.Name is NameTriple old))
		{
			return;
		}
		if (!(PawnBioAndNameGenerator.GeneratePawnName(pawn, NameStyle.Full) is NameTriple fresh))
		{
			return;
		}
		string first = profile.FirstName ? old.First : fresh.First;
		string last = profile.LastName ? old.Last : fresh.Last;
		string nick = profile.NickName ? old.Nick : fresh.Nick;
		if (!profile.NickName && profile.FirstName && fresh.Nick == fresh.First)
		{
			nick = first; // the new name used its first name as nickname; follow the kept first name
		}
		pawn.Name = new NameTriple(first, nick, last);
		if (!profile.LastName && pawn.story != null)
		{
			pawn.story.birthLastName = last;
		}
	}

	private static void ResetBackstory(Pawn pawn)
	{
		if (pawn.story == null)
		{
			return;
		}
		MethodInfo filters = typeof(PawnBioAndNameGenerator).GetMethod("GetBackstoryCategoryFiltersFor", PrivateStatic);
		FactionDef faction = pawn.Faction?.def ?? Faction.OfPlayer.def;
		List<BackstoryCategoryFilter> categories = (List<BackstoryCategoryFilter>)filters.Invoke(null, new object[2] { pawn, faction });
		bool adult = pawn.ageTracker.AgeBiologicalYearsFloat >= 20f;
		PawnBioAndNameGenerator.FillBackstorySlotShuffled(pawn, BackstorySlot.Childhood, categories, faction, adult ? BackstorySlot.Adulthood : null);
		if (adult)
		{
			PawnBioAndNameGenerator.FillBackstorySlotShuffled(pawn, BackstorySlot.Adulthood, categories, faction);
		}
		else
		{
			pawn.story.Adulthood = null;
		}
		pawn.Notify_DisabledWorkTypesChanged();
	}

	// Hairstyle, beard, tattoos, head and body shape. Skin and hair colour come from genes and stay.
	private static void ResetAppearance(Pawn pawn)
	{
		if (pawn.story == null)
		{
			return;
		}
		bool genesForceHead = pawn.genes != null && pawn.genes.GenesListForReading.Any((Gene g) => g.Active && !g.def.forcedHeadTypes.NullOrEmpty());
		if (!genesForceHead)
		{
			pawn.story.TryGetRandomHeadFromSet(DefDatabase<HeadTypeDef>.AllDefs.Where((HeadTypeDef x) => x.randomChosen));
		}
		pawn.story.bodyType = PawnGenerator.GetBodyTypeFor(pawn);
		pawn.story.hairDef = PawnStyleItemChooser.RandomHairFor(pawn);
		if (pawn.style != null)
		{
			pawn.style.beardDef = PawnStyleItemChooser.RandomBeardFor(pawn);
			if (ModsConfig.IdeologyActive && !pawn.DevelopmentalStage.Baby())
			{
				pawn.style.FaceTattoo = PawnStyleItemChooser.RandomTattooFor(pawn, TattooType.Face);
				pawn.style.BodyTattoo = PawnStyleItemChooser.RandomTattooFor(pawn, TattooType.Body);
			}
		}
		pawn.Drawer?.renderer?.SetAllGraphicsDirty();
	}

	// Genetic drug dependencies remember the tick of the last dose; that tick belongs to the old world, so the
	// colonist would arrive already in deficiency. Treat the colonist as freshly dosed and clear the built-up need.
	private static void ResetDrugNeeds(Pawn pawn)
	{
		if (pawn.genes == null)
		{
			return;
		}
		const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
		foreach (Gene gene in pawn.genes.GenesListForReading)
		{
			FieldInfo field = gene.GetType().GetField("lastIngestedTick", flags);
			if (field != null && field.FieldType == typeof(int))
			{
				field.SetValue(gene, Find.TickManager.TicksGame);
			}
		}
		foreach (Hediff h in pawn.health.hediffSet.hediffs)
		{
			if (h.GetType().Name.Contains("ChemicalDependency") && h.Severity > 0.001f)
			{
				h.Severity = 0.001f;
			}
		}
	}

	// Psychic powers: the psylink implant and the psycasts learned through it (Royalty). The implant is left to
	// this option so the health reset never strips the link while keeping the powers, or the reverse.
	private static void ResetPsychic(Pawn pawn)
	{
		if (pawn.health?.hediffSet != null)
		{
			foreach (Hediff psylink in pawn.health.hediffSet.hediffs.Where((Hediff h) => h is Hediff_Psylink).ToList())
			{
				pawn.health.RemoveHediff(psylink);
			}
		}
		if (pawn.abilities != null)
		{
			// Psycasts and every other learned ability, except the innate ones (genes) and those an existing
			// hediff (implants etc.) hands out, which would otherwise disagree with their source.
			System.Collections.Generic.HashSet<AbilityDef> keep = InnateAbilities(pawn);
			foreach (Ability ability in pawn.abilities.abilities.Where((Ability a) => a.def.IsPsycast || !keep.Contains(a.def)).ToList())
			{
				pawn.abilities.RemoveAbility(ability.def);
			}
		}
	}

	private static System.Collections.Generic.HashSet<AbilityDef> InnateAbilities(Pawn pawn)
	{
		System.Collections.Generic.HashSet<AbilityDef> keep = new System.Collections.Generic.HashSet<AbilityDef>();
		if (pawn.genes != null)
		{
			foreach (Gene gene in pawn.genes.GenesListForReading)
			{
				if (gene.def.abilities != null)
				{
					keep.UnionWith(gene.def.abilities);
				}
			}
		}
		if (pawn.health?.hediffSet != null)
		{
			foreach (Hediff h in pawn.health.hediffSet.hediffs)
			{
				if (h is Hediff_Psylink)
				{
					continue;
				}
				if (h is HediffWithComps withComps)
				{
					foreach (HediffComp comp in withComps.comps)
					{
						CollectAbilityDefs(comp.props, keep);
					}
				}
			}
		}
		return keep;
	}

	// Any AbilityDef (or list of them) a hediff comp names is an ability that comp grants.
	private static void CollectAbilityDefs(object props, System.Collections.Generic.HashSet<AbilityDef> into)
	{
		if (props == null)
		{
			return;
		}
		foreach (FieldInfo field in props.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
		{
			object value = field.GetValue(props);
			if (value is AbilityDef def)
			{
				into.Add(def);
			}
			else if (value is System.Collections.Generic.IEnumerable<AbilityDef> defs)
			{
				into.UnionWith(defs.Where((AbilityDef d) => d != null));
			}
		}
	}

	// Genes added later by a xenogerm. Germline genes (endogenes) are what the colonist was born with and stay.
	private static void ResetXenogenes(Pawn pawn)
	{
		if (pawn.genes == null || pawn.genes.Xenogenes.Count == 0)
		{
			return;
		}
		foreach (Gene gene in pawn.genes.Xenogenes.ToList())
		{
			pawn.genes.RemoveGene(gene);
		}
		// A xenotype that only lives in xenogenes (sanguophage etc.) no longer describes the pawn.
		if (pawn.genes.Xenotype != null && !pawn.genes.Xenotype.inheritable)
		{
			pawn.genes.SetXenotypeDirect(XenotypeDefOf.Baseliner);
		}
	}

	// Needs start where a freshly generated pawn would; gene resources (hemogen etc.) are topped up.
	private static void ResetNeeds(Pawn pawn)
	{
		if (pawn.needs != null)
		{
			foreach (Need need in pawn.needs.AllNeeds)
			{
				need.SetInitialLevel();
			}
		}
		if (pawn.genes != null)
		{
			foreach (Gene gene in pawn.genes.GenesListForReading)
			{
				if (gene is Gene_Resource resource)
				{
					resource.Value = resource.Max;
				}
			}
		}
	}

	private static void ResetMentalState(Pawn pawn)
	{
		if (pawn.mindState == null)
		{
			return;
		}
		pawn.mindState.mentalStateHandler?.Reset();
		pawn.mindState.inspirationHandler?.Reset();
	}

	private static void RemoveAnimalBonds(Pawn pawn)
	{
		if (pawn.relations == null)
		{
			return;
		}
		foreach (DirectPawnRelation rel in pawn.relations.DirectRelations.Where((DirectPawnRelation r) => r.def == PawnRelationDefOf.Bond).ToList())
		{
			pawn.relations.RemoveDirectRelation(rel);
		}
	}

	private static void ResetWorkAndSchedule(Pawn pawn)
	{
		if (pawn.workSettings != null)
		{
			pawn.workSettings = new Pawn_WorkSettings(pawn);
			pawn.workSettings.EnableAndInitialize();
		}
		if (pawn.timetable != null)
		{
			pawn.timetable = new Pawn_TimetableTracker(pawn);
		}
	}

	private static bool IsPersonalHistory(Hediff h)
	{
		if (IsBodyPartOfOtherMod(h) || h is Hediff_Psylink)
		{
			return false;
		}
		if (h is Hediff_Injury || h is Hediff_MissingPart || h is Hediff_AddedPart || h is Hediff_Implant || h is Hediff_Addiction || h.def.chronic)
		{
			return true;
		}
		return IsTemporaryStatus(h);
	}

	// Lingering statuses: drug highs, timed buffs/debuffs (voidsight), field effects (frenzy field), toxic gas
	// exposure, illnesses. Anything a gene owns (chemical dependency, pollution responses) is left to the gene,
	// as is a beneficial hediff with no timer, which is more likely part of what the pawn is than a passing state.
	private static bool IsTemporaryStatus(Hediff h)
	{
		// Mutants (ghouls etc.) carry their mutation as a hediff; leave such pawns alone.
		if (IsGeneLinked(h) || (h.pawn != null && h.pawn.IsMutant))
		{
			return false;
		}
		if (h.def.isBad || h is Hediff_High)
		{
			return true;
		}
		if (h is HediffWithComps withComps)
		{
			foreach (HediffComp comp in withComps.comps)
			{
				if (comp is HediffComp_Disappears || (comp is HediffComp_SeverityPerDay && comp.props is HediffCompProperties_SeverityPerDay perDay && perDay.severityPerDay < 0f))
				{
					return true;
				}
			}
		}
		return false;
	}

	private static readonly System.Collections.Generic.Dictionary<Type, bool> geneLinkedTypes = new System.Collections.Generic.Dictionary<Type, bool>();

	// A hediff class that keeps a reference to a Gene (Hediff_ChemicalDependency and the like) is driven by that gene.
	private static bool IsGeneLinked(Hediff h)
	{
		Type type = h.GetType();
		if (!geneLinkedTypes.TryGetValue(type, out bool linked))
		{
			const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			linked = type.Name.Contains("ChemicalDependency") || type.GetFields(flags).Any((FieldInfo fi) => typeof(Gene).IsAssignableFrom(fi.FieldType)) || type.GetProperties(flags).Any((PropertyInfo p) => typeof(Gene).IsAssignableFrom(p.PropertyType));
			geneLinkedTypes[type] = linked;
		}
		return linked;
	}

	// RJW sex parts (natural or artificial) are part of the body, not of the colonist's history.
	// Matched by name so this mod needs no reference to RJW.
	private static bool IsBodyPartOfOtherMod(Hediff h)
	{
		return h.GetType().GetInterfaces().Any((Type i) => i.Name == "ISexPartHediff");
	}

	private static void ResetGear(Pawn pawn)
	{
		pawn.apparel?.DestroyAll();
		pawn.equipment?.DestroyAllEquipment();
		pawn.inventory?.DestroyAll();
		PawnGenerationRequest request = MakeRequest(pawn);
		if (pawn.apparel != null)
		{
			PawnApparelGenerator.GenerateStartingApparelFor(pawn, request);
		}
		if (pawn.equipment != null)
		{
			PawnWeaponGenerator.TryGenerateWeaponFor(pawn, request);
		}
	}

	private static void ResetMemories(Pawn pawn)
	{
		MemoryThoughtHandler memories = pawn.needs?.mood?.thoughts?.memories;
		if (memories == null)
		{
			return;
		}
		foreach (Thought_Memory item in memories.Memories.ToList())
		{
			memories.RemoveMemory(item);
		}
	}
}
