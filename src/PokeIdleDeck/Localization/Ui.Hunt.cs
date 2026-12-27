namespace PokeIdleDeck;

public sealed partial class Ui
{
    public string HuntTitle => Choose("Assistente de caça", "Hunt advisor");
    public string HuntDismiss => Choose("Fechar assistente", "Close advisor");
    public string HuntLocal => Choose("Apenas local", "Local only");
    public string HuntSave => Choose("Salvar perfil", "Save slot");
    public string HuntSaveHint => Choose(
        "Salvar todas as configurações de caça deste perfil no computador",
        "Save all setups for this slot on this PC");
    public string HuntForget => Choose("Excluir arquivo salvo", "Delete saved file");
    public string HuntLive => Choose("Do jogo", "From game");
    public string HuntEstimates => Choose("Estimativas", "Estimates");
    public string HuntRuns => Choose("Partidas", "Recorded runs");
    public string HuntSetup => Choose("Pokémon / configuração", "Pokémon / setup");
    public string HuntNewSetup => Choose("Nova configuração", "New setup");
    public string HuntRenameSetup => Choose("Renomear configuração", "Rename setup");
    public string HuntDeleteSetup => Choose("Excluir configuração", "Delete setup");
    public string HuntSetupSelector => Choose("Pokémon ou configuração", "Pokémon or setup");
    public string HuntReset => Choose("Reiniciar lista", "Reset list");
    public string HuntResetHint => Choose(
        "Limpar as prévias deste perfil ao mudar de Pokémon ou de bônus",
        "Clear this slot's live comparisons when your Pokémon or boosts change");
    public string HuntUnlocked => Choose("Só liberadas", "Unlocked only");
    public string HuntUnlockedHint => Choose(
        "Incluir apenas as caças liberadas para o seu nível de treinador.",
        "Include only hunts available at your trainer level.");
    public string HuntAdd => Choose("Adicionar caça", "Add hunt");
    public string HuntClear => Choose("Limpar lista", "Clear list");
    public string HuntEntries => Choose("Seus registros", "Your entries");
    public string HuntGold => Choose("Ouro / h", "Gold / h");
    public string HuntBalanced => Choose("Equilíbrio", "Balanced");
    public string HuntBalancedHint => Choose(
        "Média dos percentuais de XP e ouro em relação à melhor taxa positiva de cada um.",
        "Average of XP and gold rates relative to the best positive rate of each.");
    public string HuntZeroDeaths => Choose("Sem mortes", "Zero deaths");
    public string HuntZeroDeathsHint => Choose(
        "Incluir apenas caças com zero mortes registradas em todas as partidas",
        "Rank only hunts with zero deaths recorded for every run");
    public string HuntRisk => Choose("Risco", "Risk");
    public string HuntTarget => Choose("Caça", "Hunt");
    public string HuntEmpty => Choose("Nenhuma caça para comparar", "No hunts to rank yet");
    public string HuntEmptyManual => Choose(
        "Adicione uma caça com as taxas necessárias ou ajuste os filtros.",
        "Add a hunt with the required rates or adjust the filters.");
    public string HuntEmptyLive => Choose(
        "Confira a conta em foco e os filtros de caça.",
        "Check the focused game and hunt filters.");
    public string HuntRemove => Choose("Remover registro", "Remove entry");
    public string HuntCloseEditor => Choose("Fechar editor", "Close editor");
    public string HuntBatch => Choose("Em lote", "Batch");
    public string HuntBatchHint => Choose(
        "Cole um registro por linha. Você também pode usar tabulações. Deixe em branco os campos desconhecidos.",
        "Paste one entry per line. Tabs also work. Leave unknown fields empty.");
    public string HuntRows => Choose("Linhas para adicionar", "Rows to add");
    public string HuntPokemon => Choose("Pokémon / caça", "Pokémon / hunt");
    public string HuntMap => Choose("Mapa", "Map");
    public string HuntRiskPercent => Choose("Risco (%)", "Risk (%)");
    public string HuntMinutes => Choose("Minutos", "Minutes");
    public string HuntDeaths => Choose("Mortes", "Deaths");
    public string HuntEntryHint => Choose(
        "Mapa, abates, risco, shinies e mortes são opcionais. XP, ouro e abates aceitam K, M e B. Use ponto ou vírgula para decimais, sem separador de milhar.",
        "Map, kills, risk, shinies and deaths are optional. XP, gold and kills accept K, M and B. Use a decimal point or comma without thousands separators.");
    public string HuntCancel => Choose("Cancelar", "Cancel");
    public string HuntSetupHint => Choose(
        "Separe as comparações por Pokémon, nível ou conjunto de habilidades.",
        "Use a Pokémon, level or build to keep comparisons separate.");
    public string HuntSetupName => Choose("Nome da configuração", "Setup name");
    public string HuntApply => Choose("Aplicar", "Apply");
}
