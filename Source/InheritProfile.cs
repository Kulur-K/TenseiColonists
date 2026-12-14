using Verse;

namespace TenseiColonists;

// What a colonist keeps from their previous life. One shared profile lives in the mod settings;
// a saved colonist may carry its own copy instead (see TenseiSettings.Overrides).
public class InheritProfile : IExposable
{
	// Who they are
	public bool FirstName = true;
	public bool NickName = true;
	public bool LastName = true;
	public bool JobTitle = true;
	public bool Backstory = true;
	public bool Appearance = true;
	public bool Traits = true;
	// What they can do
	public bool Skills = false;
	public bool Passions = true;
	public bool Xenogenes = false;
	public bool Health = false;
	public bool Implants = false;
	public bool Psychic = false;
	public bool Gear = false;
	public bool Memories = false;
	public bool Romance = true;
	public bool Family = true;
	public bool Records = false;
	public bool Title = false;
	public bool IdeologyMatchPlayer = false;

	public InheritProfile Copy()
	{
		return (InheritProfile)MemberwiseClone();
	}

	public void ExposeData()
	{
		// Files written before 0.1.0 defaults changed left out values equal to true, so a missing value still means true.
		Scribe_Values.Look(ref FirstName, "firstName", true, forceSave: true);
		Scribe_Values.Look(ref NickName, "nickName", true, forceSave: true);
		Scribe_Values.Look(ref LastName, "lastName", true, forceSave: true);
		Scribe_Values.Look(ref JobTitle, "jobTitle", true, forceSave: true);
		Scribe_Values.Look(ref Backstory, "backstory", true, forceSave: true);
		Scribe_Values.Look(ref Appearance, "appearance", true, forceSave: true);
		Scribe_Values.Look(ref Traits, "traits", true, forceSave: true);
		Scribe_Values.Look(ref Skills, "skills", true, forceSave: true);
		Scribe_Values.Look(ref Xenogenes, "xenogenes", true, forceSave: true);
		Scribe_Values.Look(ref Health, "health", true, forceSave: true);
		Scribe_Values.Look(ref Psychic, "psychic", true, forceSave: true);
		Scribe_Values.Look(ref Gear, "gear", true, forceSave: true);
		Scribe_Values.Look(ref Memories, "memories", true, forceSave: true);
		Scribe_Values.Look(ref Romance, "romance", true, forceSave: true);
		Scribe_Values.Look(ref Family, "family", true, forceSave: true);
		Scribe_Values.Look(ref Records, "records", true, forceSave: true);
		Scribe_Values.Look(ref Title, "title", true, forceSave: true);
		Scribe_Values.Look(ref IdeologyMatchPlayer, "ideologyMatchPlayer", true, forceSave: true);
		// Split out of "skills" and "health" later: an older file gets what its parent setting did.
		bool oldFile = Scribe.mode == LoadSaveMode.LoadingVars && Scribe.loader.curXmlParent?["passions"] == null;
		Scribe_Values.Look(ref Passions, "passions", true, forceSave: true);
		Scribe_Values.Look(ref Implants, "implants", true, forceSave: true);
		if (oldFile)
		{
			Passions = Skills;
			Implants = Health;
		}
	}
}
