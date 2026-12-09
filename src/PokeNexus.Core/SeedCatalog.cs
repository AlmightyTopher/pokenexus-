namespace PokeNexus.Core;

public static class SeedCatalog
{
    public static GameCatalog Seed() => new()
    {
        Games =
        [
            new(GameId.Create("pokemon-red"), "Pokémon Red", GamePlatform.GameBoy),
            new(GameId.Create("pokemon-blue"), "Pokémon Blue", GamePlatform.GameBoy),
            new(GameId.Create("pokemon-yellow"), "Pokémon Yellow", GamePlatform.GameBoy),
            new(GameId.Create("pokemon-gold"), "Pokémon Gold", GamePlatform.GameBoyColor),
            new(GameId.Create("pokemon-silver"), "Pokémon Silver", GamePlatform.GameBoyColor),
            new(GameId.Create("pokemon-crystal"), "Pokémon Crystal", GamePlatform.GameBoyColor),
            new(GameId.Create("pokemon-ruby"), "Pokémon Ruby", GamePlatform.GameBoyAdvance),
            new(GameId.Create("pokemon-sapphire"), "Pokémon Sapphire", GamePlatform.GameBoyAdvance),
            new(GameId.Create("pokemon-emerald"), "Pokémon Emerald", GamePlatform.GameBoyAdvance),
            new(GameId.Create("pokemon-fire-red"), "Pokémon FireRed", GamePlatform.GameBoyAdvance),
            new(GameId.Create("pokemon-leaf-green"), "Pokémon LeafGreen", GamePlatform.GameBoyAdvance),
            new(GameId.Create("pokemon-diamond"), "Pokémon Diamond", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-pearl"), "Pokémon Pearl", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-platinum"), "Pokémon Platinum", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-heart-gold"), "Pokémon HeartGold", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-soul-silver"), "Pokémon SoulSilver", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-black"), "Pokémon Black", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-white"), "Pokémon White", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-black-2"), "Pokémon Black 2", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-white-2"), "Pokémon White 2", GamePlatform.NintendoDS),
            new(GameId.Create("pokemon-x"), "Pokémon X", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-y"), "Pokémon Y", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-omega-ruby"), "Pokémon Omega Ruby", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-alpha-sapphire"), "Pokémon Alpha Sapphire", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-sun"), "Pokémon Sun", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-moon"), "Pokémon Moon", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-ultra-sun"), "Pokémon Ultra Sun", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-ultra-moon"), "Pokémon Ultra Moon", GamePlatform.Nintendo3DS),
            new(GameId.Create("pokemon-lets-go-pikachu"), "Pokémon: Let's Go, Pikachu!", GamePlatform.Switch),
            new(GameId.Create("pokemon-lets-go-eevee"), "Pokémon: Let's Go, Eevee!", GamePlatform.Switch),
            new(GameId.Create("pokemon-sword"), "Pokémon Sword", GamePlatform.Switch),
            new(GameId.Create("pokemon-shield"), "Pokémon Shield", GamePlatform.Switch),
            new(GameId.Create("pokemon-brilliant-diamond"), "Pokémon Brilliant Diamond", GamePlatform.Switch),
            new(GameId.Create("pokemon-shining-pearl"), "Pokémon Shining Pearl", GamePlatform.Switch),
            new(GameId.Create("pokemon-legends-arceus"), "Pokémon Legends: Arceus", GamePlatform.Switch),
            new(GameId.Create("pokemon-scarlet"), "Pokémon Scarlet", GamePlatform.Switch),
            new(GameId.Create("pokemon-violet"), "Pokémon Violet", GamePlatform.Switch),
            new(GameId.Create("pokemon-legends-z-a"), "Pokémon Legends: Z-A", GamePlatform.Switch),
        ],
    };
}