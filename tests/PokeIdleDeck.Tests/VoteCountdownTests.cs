using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class VoteCountdownTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    [Fact]
    public async Task NoReadOutsideFocusAndNoLateResultAfterSwitchingAccounts()
    {
        static Task<string> Unexpected(string method, string json) => throw new Xunit.Sdk.XunitException(method);
        Assert.Null(await VoteReader.ReadAsync(Unexpected, () => false));

        var active = true;
        var released = false;
        Task<string> Call(string method, string payload)
        {
            if (method == "Runtime.releaseObjectGroup") released = true;
            else
            {
                Assert.Equal("Runtime.evaluate", method);
                Assert.Contains("btn-votar", payload);
                active = false;
            }
            return Task.FromResult("{}");
        }
        Assert.Null(await VoteReader.ReadAsync(Call, () => active, _ => throw new Xunit.Sdk.XunitException("Unexpected fallback")));
        Assert.True(released);
        active = true;
        Assert.Null(await VoteReader.ReadAsync((_, _) => Task.FromResult("{}"), () => active, _ =>
        {
            active = false;
            return Task.FromResult("5640");
        }));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("null")]
    [InlineData("86401")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("\"123\"")]
    [InlineData("{}")]
    public void RejectsUnavailableOrUnexpectedReadings(string? json) => Assert.Null(VoteReading.Parse(json));

    [Fact]
    public void IdenticalPanelTextDoesNotRestartTheClockAndClosingKeepsTheDeadline()
    {
        var clock = new VoteCountdown();
        var reading = VoteReading.Parse("5640");
        clock.Observe(reading, Start);
        clock.Observe(reading, Start.AddSeconds(15));
        clock.Observe(VoteReading.Parse("\"closed\""), Start.AddMinutes(1));
        Assert.Equal(5580, clock.Remaining(Start.AddMinutes(1)));
        Assert.Equal(1, clock.Remaining(Start.AddMilliseconds(5639999)));
        Assert.Equal(0, clock.Remaining(Start.AddDays(1)));
        clock.Observe(new VoteReading(85200), Start.AddDays(1));
        Assert.Equal(85200, clock.Remaining(Start.AddDays(1)));
        clock.Observe(null, Start.AddDays(1));
        Assert.Null(clock.Remaining(Start.AddDays(1)));
    }

    [Theory]
    [InlineData(5640, "1h 34m")]
    [InlineData(3600, "1h 0m")]
    [InlineData(3599, "59m 59s")]
    [InlineData(60, "1m 0s")]
    [InlineData(3, "3s")]
    [InlineData(null, "")]
    public void FormatsLikeTheVotePanel(int? seconds, string expected)
    {
        var account = new AccountViewModel(1, new Preferences());
        account.ShowVote(seconds);
        Assert.Equal(expected, account.VoteTime);
    }

    [Theory]
    [InlineData(AccountState.Loading)]
    [InlineData(AccountState.Clearing)]
    [InlineData(AccountState.Failed)]
    [InlineData(AccountState.Closed)]
    public void NewDocumentCannotInheritPreviousDeadline(AccountState state)
    {
        var deck = new DeckViewModel(new Preferences());
        var first = deck.Accounts[0];
        var second = deck.Accounts[1];
        first.State = AccountState.Ready;
        first.Vote.Observe(new VoteReading(1200), Start);
        second.Vote.Observe(new VoteReading(30), Start);
        first.ShowVote(first.Vote.Remaining(Start));
        first.State = state;
        Assert.Empty(first.VoteTime);
        Assert.Null(first.Vote.Remaining(Start));
        Assert.Equal(30, second.Vote.Remaining(Start));
    }
}
