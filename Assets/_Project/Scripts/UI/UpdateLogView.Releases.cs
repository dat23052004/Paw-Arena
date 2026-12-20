namespace PawArena.UI.Updates
{
    public sealed partial class UpdateLogView
    {
        private readonly struct Entry
        {
            public readonly string Icon, Title, Body;
            public Entry(string icon, string title, string body)
            {
                Icon = icon;
                Title = title;
                Body = body;
            }
        }

        private sealed class Release
        {
            public readonly string Version, Date, Title, Scene, Hero;
            public readonly Entry[] News, Changes;
            public readonly string[] Fixes;
            public Release(string version, string date, string title, string scene, string hero,
                Entry[] news, Entry[] changes, params string[] fixes)
            {
                Version = version;
                Date = date;
                Title = title;
                Scene = scene;
                Hero = hero;
                News = news;
                Changes = changes;
                Fixes = fixes;
            }
        }

        private static readonly Release[] Releases =
        {
            new("5", "Dec 19", "Krampus's Revenge", "Solstice", "Krampus",
                new Entry[]
                {
                    new("Krampaws", "Krampus's Revenge", "Earn a spin for every two KOs. Pick Krampaws or the Candy Cane Hook as your prize."),
                    new("Hook", "Candy Cane Hook", "Catch an opponent with your candy cane and pull them towards you."),
                    new("MidnightEgg", "Winter eggs", "Visit the egg stand to see both winter eggs. Check the odds before you hatch."),
                    new("Flake", "Noel Pass", "Complete quests and collect snowflakes to spend in the Gift Shop."),
                    new("Empress", "Aurora Empress", "Launch a snowball to send your opponent flying across the arena."),
                    new("Subwoofer", "Bass Drop", "Turn up the volume with Equalizer and push back everyone nearby.")
                },
                new Entry[]
                {
                    new("Yeti", "Winter collection", "Watch each ability in action. Browse other bundles with the arrows and tap a card to switch."),
                    new("Flake", "Frost Breath", "Abomeownable can chill and slow opponents caught in a cone of ice.")
                },
                "Closing the winter wheel now takes you back to where you opened it.",
                "Switching AFK on or off keeps your cat in place."),
            new("4","Nov 7","Shop & UI refresh","WinterStages","Equalizer",
                new Entry[]
                {
                    new("Coins","Shop cards","Check the price and contents of a bundle before buying it."),
                    new("Prime","Prime","See which offers cost Prime and which you can buy with Coins."),
                    new("Gift","Gifts","Look for the gift icon on offers you can share.")
                },
                new Entry[] { new("Beats","Inventory cards","Choose an item to see its full description and rarity.") },
                "Settings and AFK show their current state.", "Missing item icons have been restored."),
            new("3","Oct 31","Event rewards","Solstice","MidnightEgg",
                new Entry[]
                {
                    new("Star","Reward track","Follow the event track to see which prize you can unlock next."),
                    new("Gift","Claim rewards","Collect unlocked prizes from the Rewards tab."),
                    new("Coins","Event currency","Visit the event shop to spend your seasonal currency.")
                },
                new Entry[] {new("GoldFlare","Reward rarity","Each prize now carries its rarity colour.")},
                "Event purchases keep your Coins and Prime balances separate."),
            new("2","Oct 24","Inventory improvements","WinterStages","Beats",
                new Entry[]
                {
                    new("Beats","Furs","Pick a fur to get a closer look at your outfit."),
                    new("Hook","Abilities","Check how a skill works before you equip it."),
                    new("FrostSpark","Effects","See when an effect plays and where you can equip it.")
                },
                new Entry[] {new("Gift","Inventory tabs","Switch between furs, abilities, gear, effects and emotes.")},
                "Your active inventory tab stays highlighted while browsing."),
            new("1","Oct 17","Lobby polish","SnowLane","Snowfall",
                new Entry[]
                {
                    new("Star","AFK","Take a break between rounds without leaving the lobby."),
                    new("Coins","Balances","Keep track of your Coins while you explore."),
                    new("Gift","Daily rewards","Return each day to collect a bigger reward.")
                },
                new Entry[] {new("FrostSpark","Lobby HUD","Updated the navigation icons and reward labels.")},
                "AFK now shows a clear On or Off label."),
            new("0.5","Oct 14","Welcome to Paw Arena","Solstice","Beats",
                new Entry[]
                {
                    new("Star","Arena","Stay on the platform. Punch, grab and throw your opponents."),
                    new("Beats","Inventory","Choose your cat's first look and equip an ability."),
                    new("Gift","Emotes","Open the emote wheel to say hello to other players.")
                },
                new Entry[] {new("Coins","Shop","Browse available items from the lobby.")})
        };
    }
}
