namespace HarvestableBirchBark
{
    internal class HBBSettings : JsonModSettings
    {
        [Section("Harvest")]

        [Name("Interaction Key")]
        [Description("Default: Mouse0 - Key used to harvest birch bark from a birch tree.")]
        public KeyCode InteractionKey = KeyCode.Mouse0;

        [Name("Harvest Time")]
        [Description("Default: 20 min - Time required to harvest birch bark from a birch tree. Requires a knife in the inventory.")]
        [Slider(5, 60, 12, NumberFormat = "{0:0} min")]
        public int HarvestMinutes = 20;

        [Name("Extra Birch Bark Chance")]
        [Description("Default: 5% - Chance to receive a second birch bark when harvesting.")]
        [Slider(0, 15, 16, NumberFormat = "{0:0}%")]
        public int ExtraBirchBarkChance = 5;

        [Name("Bark Respawn Time")]
        [Description("Default: 30 days - In-game days before a harvested birch tree can be harvested again.")]
        [Slider(1, 100, 100, NumberFormat = "{0:0} days")]
        public int RespawnDays = 30;
    }

    internal static class Settings
    {
        internal static HBBSettings options = null!;

        internal static void OnLoad()
        {
            options = new HBBSettings();
            options.AddToModSettings("Birch Bark Harvesting");
        }
    }
}
