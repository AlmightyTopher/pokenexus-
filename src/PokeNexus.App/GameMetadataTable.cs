using PokeNexus.Core;

namespace PokeNexus.App;

// Local, editorial per-game metadata (release year + synopsis) in Oak's voice.
// Kept out of the Libretro/PokéAPI providers deliberately: this is stable
// editorial data, not something to fetch at runtime.
public static class GameMetadataTable
{
    public static (int Year, string Summary) Get(GameId id) => _table.TryGetValue(id.Value, out var m)
        ? m
        : (0, "");

    private static readonly Dictionary<string, (int Year, string Summary)> _table = new(StringComparer.Ordinal)
    {
        ["pokemon-red"] = (1996, "Your journey through Kanto begins in Pallet Town. Catch and train Pokémon, earn eight Gym Badges, and rise to become the Champion."),
        ["pokemon-blue"] = (1996, "Kanto's parallel adventure, with different Pokémon to discover. Team Rocket blocks your path as you climb toward the Pokémon League."),
        ["pokemon-yellow"] = (1998, "A Pikachu follows at your heels through Kanto, just like the anime. Face Team Rocket and the familiar trio of Jessie and James."),
        ["pokemon-gold"] = (1999, "Travel the Johto region — then return to Kanto for a two-region adventure. New Pokémon, new moves, and the legendary beasts await."),
        ["pokemon-silver"] = (1999, "The Johto journey's counterpart, told under Lugia's legend. Day and night pass in real time, changing which Pokémon appear."),
        ["pokemon-crystal"] = (2000, "The first adventure with a playable female trainer and animated battle sprites. Chase the legendary Suicune across Johto."),
        ["pokemon-ruby"] = (2002, "The Hoenn region overflows with water and life. Stop Team Magma from awakening Groudon and master the new double battles."),
        ["pokemon-sapphire"] = (2002, "Hoenn's other path, facing Team Aqua and the sea titan Kyogre. Dive, surf, and build a secret base of your own."),
        ["pokemon-emerald"] = (2004, "The definitive Hoenn story: both villainous teams, and Rayquaza descending to end their clash. The Battle Frontier awaits after."),
        ["pokemon-fire-red"] = (2004, "A remake of the original Kanto journey, adding the Sevii Islands. Rediscover where it all began, polished and expanded."),
        ["pokemon-leaf-green"] = (2004, "The LeafGreen take on Kanto's classic, with the Sevii Islands and wireless trading built in."),
        ["pokemon-diamond"] = (2006, "Sinnoh's myths rise on Mt. Coronet. Stand against Team Galactic as they reach for Dialga and the power of time."),
        ["pokemon-pearl"] = (2006, "The Pearl side of Sinnoh, where Palkia governs space. Train, contest, and battle through a land of legend."),
        ["pokemon-platinum"] = (2008, "The expanded Sinnoh story, ending in the Distortion World and a showdown with the renegade Giratina."),
        ["pokemon-heart-gold"] = (2009, "Johto reborn, with your partner Pokémon walking beside you. Claim the Johto League, then return to Kanto."),
        ["pokemon-soul-silver"] = (2009, "A faithful Johto remake told under Lugia, following your partner across two regions."),
        ["pokemon-black"] = (2010, "Unova's clash of truth versus ideals. Face Team Plasma and N, and meet Reshiram as the story turns."),
        ["pokemon-white"] = (2010, "Unova from the other side, where Zekrom answers the call of ideals over truth."),
        ["pokemon-black-2"] = (2012, "Return to Unova two years later. New towns, a new story, and the fused Kyurem forms await."),
        ["pokemon-white-2"] = (2012, "The Unova sequel's counterpart, reuniting old friends against a frozen new threat."),
        ["pokemon-x"] = (2013, "Kalos introduces Mega Evolution in full 3D. Uncover the mystery of the ultimate weapon and the life-giver Xerneas."),
        ["pokemon-y"] = (2013, "The Y journey through Kalos, where Yveltal's legend and Mega Evolution reshape every battle."),
        ["pokemon-omega-ruby"] = (2014, "Hoenn reborn with Mega Evolution and primal legendaries. A new chapter of the Ruby story unfolds."),
        ["pokemon-alpha-sapphire"] = (2014, "Hoenn's sapphire story reimagined, diving into the primal power of the sea."),
        ["pokemon-sun"] = (2016, "Alola's island trials replace the classic gyms. A new region, new forms, and the light of Solgaleo."),
        ["pokemon-moon"] = (2016, "Alola under the moon, where Lunala's mystery and the island guardians await."),
        ["pokemon-ultra-sun"] = (2017, "An alternate Alola where Necrozma steals the light. New Ultra Beasts and a deeper legend to uncover."),
        ["pokemon-ultra-moon"] = (2017, "The Ultra Moon tale — rescue the light and face Necrozma's fused forms."),
        ["pokemon-lets-go-pikachu"] = (2018, "Kanto remade in the style of Yellow, with a partner Pikachu at your side. A gentle, modern re-entry to the region."),
        ["pokemon-lets-go-eevee"] = (2018, "A Kanto revisit with Eevee as your companion, reimagined for a new generation of trainers."),
        ["pokemon-sword"] = (2019, "Galar's stadiums roar as Dynamax battles erupt. Explore the open Wild Area and challenge the Champion."),
        ["pokemon-shield"] = (2019, "Galar from the Shield side, with its own version-exclusive Pokémon and the same Champion's Cup."),
        ["pokemon-brilliant-diamond"] = (2021, "A faithful Sinnoh remake in a chibi style, returning to the original Diamond journey."),
        ["pokemon-shining-pearl"] = (2021, "Sinnoh's Pearl story, faithfully remade with modern conveniences."),
        ["pokemon-legends-arceus"] = (2022, "Journey to ancient Hisui in an action-oriented adventure. Survey wild Pokémon and build the region's first Pokédex."),
        ["pokemon-scarlet"] = (2022, "An open-world Paldea with three intertwining storylines. Ride your legendary and choose your own path."),
        ["pokemon-violet"] = (2022, "Paldea's open world from the Violet side, where past and future meet."),
        ["pokemon-legends-z-a"] = (2025, "A return to Lumiose City in a reimagined Kalos, mid-redevelopment and full of mystery."),
    };
}
