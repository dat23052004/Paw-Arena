namespace PawArena.Gameplay.Combat
{
    /// <summary>Playable abilities. New values are appended for save compatibility.</summary>
    public enum CatCombatAbility
    {
        Dash,
        NineLives,
        Hiss,
        Pounce,
        Anchor,
        Stomp,
        Catnip,
        FluffUp,
        Hairball,
        SharkAttack,
        WindShurikens,
        CandyHook,
        SnowballCannon,
        FrostBreath,
        BassDrop,
    }
    // Keep enum values stable for existing prefabs, saves and the HUD.
    public static class AbilityRoster
    {
        private static readonly CatCombatAbility[] Skills =
        {
            CatCombatAbility.Dash, CatCombatAbility.Pounce, CatCombatAbility.Hiss,
            CatCombatAbility.Anchor, CatCombatAbility.Stomp, CatCombatAbility.Catnip,
            CatCombatAbility.FluffUp, CatCombatAbility.Hairball, CatCombatAbility.NineLives,
            CatCombatAbility.SharkAttack, CatCombatAbility.WindShurikens, CatCombatAbility.CandyHook,
            CatCombatAbility.SnowballCannon, CatCombatAbility.FrostBreath, CatCombatAbility.BassDrop
        };

        public static string ItemId(CatCombatAbility skill) => skill switch
        {
            CatCombatAbility.Dash => "ability_dash",
            CatCombatAbility.Pounce => "ability_pounce",
            CatCombatAbility.Hiss => "ability_hiss",
            CatCombatAbility.Anchor => "ability_anchor",
            CatCombatAbility.Stomp => "ability_stomp",
            CatCombatAbility.Catnip => "ability_catnip",
            CatCombatAbility.FluffUp => "ability_fluff_up",
            CatCombatAbility.Hairball => "ability_hairball",
            CatCombatAbility.NineLives => "ability_nine_lives",
            CatCombatAbility.SharkAttack => "ability_shark_attack",
            CatCombatAbility.WindShurikens => "ability_wind_shurikens",
            CatCombatAbility.CandyHook => "ability_candy_hook",
            CatCombatAbility.SnowballCannon => "ability_snowball_cannon",
            CatCombatAbility.FrostBreath => "ability_frost_breath",
            CatCombatAbility.BassDrop => "ability_bass_drop",
            _ => null
        };

        public static bool TryResolve(string id, out CatCombatAbility skill)
        {
            foreach (var entry in Skills)
            {
                if (ItemId(entry) == id) { skill = entry; return true; }
            }
            skill = CatCombatAbility.Dash;
            return false;
        }

        public static CatCombatAbility Cycle(CatCombatAbility skill, int step)
        {
            int index = System.Array.IndexOf(Skills, skill);
            return Skills[(index + (step < 0 ? -1 : 1) + Skills.Length) % Skills.Length];
        }
    }
}
