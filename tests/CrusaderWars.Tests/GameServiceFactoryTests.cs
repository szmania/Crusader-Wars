using System;
using CrusaderWars.client;
using CrusaderWars.games;
using Xunit;

namespace CrusaderWars.Tests;

public class GameServiceFactoryTests
{
    [Fact]
    public void GetGameService_Attila_ReturnsAttilaGameService()
    {
        var service = GameServiceFactory.GetGameService("attila");
        Assert.NotNull(service);
        Assert.IsType<AttilaGameService>(service);
    }

    [Fact]
    public void GetGameService_Rome2_ReturnsRome2GameService()
    {
        var service = GameServiceFactory.GetGameService("rome_2");
        Assert.NotNull(service);
        Assert.IsType<Rome2GameService>(service);
    }

    [Fact]
    public void GetGameService_Unknown_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => GameServiceFactory.GetGameService("UnknownGame"));
    }

    [Theory]
    [InlineData("DefaultCK3", "attila")]
    [InlineData("TheFallenEagle", "attila")]
    [InlineData("RealmsInExile", "attila")]
    [InlineData("AGOT", "attila")]
    [InlineData("BronzeAgeReborn", "rome_2")]
    public void ResolveGameTypeFromPlaythrough_KnownPlaythroughs_ReturnsCorrectGameType(string playthrough, string expectedGameType)
    {
        var result = GameServiceFactory.ResolveGameTypeFromPlaythrough(playthrough);
        Assert.Equal(expectedGameType, result);
    }

    [Fact]
    public void ResolveGameTypeFromPlaythrough_EmptyString_ReturnsAttila()
    {
        var result = GameServiceFactory.ResolveGameTypeFromPlaythrough(string.Empty);
        Assert.Equal("attila", result);
    }

    [Fact]
    public void ResolveGameTypeFromPlaythrough_Null_ReturnsAttila()
    {
        var result = GameServiceFactory.ResolveGameTypeFromPlaythrough(null);
        Assert.Equal("attila", result);
    }

    [Fact]
    public void ResolveGameTypeFromPlaythrough_UnknownPlaythrough_ReturnsAttila()
    {
        var result = GameServiceFactory.ResolveGameTypeFromPlaythrough("UnknownPlaythrough");
        Assert.Equal("attila", result);
    }

    [Fact]
    public void GetCurrentGameService_Default_ReturnsAttilaService()
    {
        // Reset any cached service
        typeof(GameServiceFactory)
            .GetField("_currentService", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            ?.SetValue(null, null);

        var service = GameServiceFactory.GetCurrentGameService();
        Assert.NotNull(service);
        Assert.IsType<AttilaGameService>(service);
    }

    [Fact]
    public void GetCurrentGameService_AfterSet_ReturnsSetService()
    {
        var rome2Service = GameServiceFactory.GetGameService("rome_2");
        GameServiceFactory.SetCurrentGameService(rome2Service);

        var service = GameServiceFactory.GetCurrentGameService();
        Assert.Same(rome2Service, service);
    }

    [Fact]
    public void GetGameService_ReturnsSingletonInstances()
    {
        var attila1 = GameServiceFactory.GetGameService("attila");
        var attila2 = GameServiceFactory.GetGameService("attila");
        Assert.Same(attila1, attila2);

        var rome21 = GameServiceFactory.GetGameService("rome_2");
        var rome22 = GameServiceFactory.GetGameService("rome_2");
        Assert.Same(rome21, rome22);
    }

    // --- Edition-aware override tests (Attila EE support, plan task 10.1) ---

    [Fact]
    public void GetGameService_Attila_ShortcutName_IsNonEmptyLnk()
    {
        // Exact name is edition-dependent (VAR_attila_path may point at ATTILA_EE.exe),
        // so only assert the shape: non-empty and a .lnk shortcut name.
        var name = GameServiceFactory.GetGameService("attila").GetShortcutName();
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.EndsWith(".lnk", name, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetGameService_Attila_LinuxShortcutName_IsNonEmptyLnk()
    {
        var name = GameServiceFactory.GetGameService("attila").GetLinuxShortcutName();
        Assert.False(string.IsNullOrWhiteSpace(name));
        Assert.EndsWith(".lnk", name, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GetGameService_Attila_DisplayName_IsNonEmpty()
    {
        var name = GameServiceFactory.GetGameService("attila").GetDisplayName();
        Assert.False(string.IsNullOrWhiteSpace(name));
    }

    [Fact]
    public void GetGameService_Rome2_ShortcutName_IsExpected()
    {
        Assert.Equal("CC Rome2.lnk", GameServiceFactory.GetGameService("rome_2").GetShortcutName());
    }

    [Fact]
    public void GetGameService_Rome2_DisplayName_IsExpected()
    {
        Assert.Equal("Total War: Rome 2", GameServiceFactory.GetGameService("rome_2").GetDisplayName());
    }

    [Fact]
    public void GetGameService_Rome2_LinuxShortcutName_IsExpected()
    {
        Assert.Equal("Rome2 CC.lnk", GameServiceFactory.GetGameService("rome_2").GetLinuxShortcutName());
    }
}
