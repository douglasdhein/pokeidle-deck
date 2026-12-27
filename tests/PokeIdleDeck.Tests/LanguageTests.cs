using PokeIdleDeck.Models;
using PokeIdleDeck.Services;
using PokeIdleDeck.ViewModels;

namespace PokeIdleDeck.Tests;

public sealed class LanguageTests
{
    [Fact]
    public void SwitchingLanguageReformatsRatesWithoutChangingTheSavedSetupOrAnInvalidDraft()
    {
        var original = Ui.Text.IsPortuguese ? AppLanguage.Portuguese : AppLanguage.English;
        try
        {
            Ui.SetLanguage(AppLanguage.Portuguese);
            var sample = new HuntSample("Caverna", 60, 1_250_000, 30_000, null, "Johto");
            var saved = new HuntSetup(HuntSetupViewModel.DefaultName, [sample], []);
            var setup = new HuntSetupViewModel(saved, () => Assert.Fail("Changing language marked the setup as edited."));
            var comparison = setup.Estimates;
            comparison.SelectedMap = "Johto";
            comparison.Batch = true;
            comparison.Paste = "Teste;inválido;20";
            Assert.False(comparison.Submit());
            Assert.StartsWith("Linha 1", comparison.Error);
            Assert.Equal("Configuração atual", setup.Name);
            Assert.Equal("1,25 mi", Assert.Single(comparison.Rows).XP);

            Ui.SetLanguage(AppLanguage.English);
            setup.RefreshLanguage();
            Assert.StartsWith("Line 1", comparison.Error);
            Assert.Equal("1.25M", Assert.Single(comparison.Rows).XP);
            Assert.Equal("Current setup", setup.Name);
            Assert.Equal("Teste;inválido;20", comparison.Paste);
            Assert.Equal("Johto", comparison.SelectedMap);
            Assert.Equal("Caverna", comparison.Title);
            Assert.Same(sample, Assert.Single(setup.Snapshot().Estimates));

            Ui.SetLanguage(AppLanguage.Portuguese);
            setup.RefreshLanguage();
            Assert.Equal(saved.Name, setup.Snapshot().Name);
            Assert.Equal("1,25 mi", Assert.Single(comparison.Rows).XP);
        }
        finally { Ui.SetLanguage(original); }
    }

    [Theory]
    [InlineData(AppLanguage.Portuguese, "Caças", "Carregando", "Conta 1", "Recarregar página")]
    [InlineData(AppLanguage.English, "Hunts", "Loading", "Account 1", "Reload page")]
    public void ProfileLabelsAndNoticesFollowTheLanguageWithoutRenamingAccounts(
        AppLanguage language, string label, string state, string name, string notice)
    {
        var original = Ui.Text.IsPortuguese ? AppLanguage.Portuguese : AppLanguage.English;
        try
        {
            var settings = new Preferences();
            var profile = new AccountViewModel(1, settings) { State = AccountState.Loading };
            profile.SetNotice(() => Ui.Text.Reload);
            Ui.SetLanguage(language);
            settings.Language = language;
            Assert.Equal(label, Ui.Text.HuntsButton);
            Assert.Equal(name, profile.EditableName);
            Assert.Equal("Account 1", profile.Options.Name);
            Assert.Equal(state, profile.StateLabel);
            Assert.Equal(notice, profile.Notice);
            profile.EditableName = "Minha conta";
            Assert.Equal("Minha conta", profile.DisplayName);
        }
        finally { Ui.SetLanguage(original); }
    }
}
