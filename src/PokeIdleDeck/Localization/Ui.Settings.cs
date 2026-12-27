namespace PokeIdleDeck;

public sealed partial class Ui
{
    public string SettingsTitle => Choose("Configurações do deck", "Deck settings");
    public string SettingsClose => Choose("Fechar configurações", "Close settings");
    public string SettingsHeading => Choose("Configurações", "Settings");
    public string SettingsDone => Choose("Concluir", "Done");
    public string SettingsSaved => Choose("As alterações são salvas neste computador.", "Changes are saved locally.");
    public string SettingsGeneral => Choose("Geral", "General");
    public string SettingsAccounts => Choose("Perfis", "Accounts");
    public string SettingsAbout => Choose("Sobre", "About");
    public string SettingsLayout => Choose("Visualização inicial", "Layout at launch");
    public string SettingsDefaultLayout => Choose("Visualização padrão", "Default layout");
    public string SettingsDefaultZoom => Choose("Zoom padrão", "Default zoom");
    public string SettingsProfilesAtLaunch => Choose("Perfis ao iniciar", "Accounts at launch");
    public string SettingsStartupMode => Choose("Modo de inicialização", "Startup mode");
    public string SettingsStartupSelected => Choose("Selecionados", "Selected");
    public string SettingsStartupEmpty => Choose("Vazio", "Empty");
    public string SettingsStartupHint => Choose(
        "Restaurar reabre os perfis que estavam abertos ao sair. Selecionados abre os perfis marcados na aba Perfis. Vazio inicia o deck com todos os perfis fechados.",
        "Restore reopens the last set of profiles. Selected opens only the slots you choose in Accounts. Empty starts with all slots closed.");
    public string SettingsShowMonitor => Choose("Exibir monitor de desempenho", "Show performance monitor");
    public string SettingsRules => Choose(
        "O PokeIdle limita o número de contas por pessoa e por rede. Vincule suas contas no jogo e consulte as regras em pokeidle.io/terms.",
        "PokeIdle limits accounts per person and network. Link your accounts in the game and check the current rules at pokeidle.io/terms.");
    public string SettingsSelectAccount => Choose("Selecionar perfil", "Select account");
    public string SettingsSlot => Choose("Perfil", "Slot");
    public string SettingsDisplayName => Choose("Nome de exibição", "Display name");
    public string SettingsOpenAtStartup => Choose("Abrir no modo Selecionados", "Open in Selected startup mode");
    public string SettingsMuteAccount => Choose("Silenciar este perfil", "Mute this account");
    public string SettingsUseDefault => Choose("Usar padrão", "Use default");
    public string SettingsClearHint => Choose(
        "A limpeza encerra a sessão deste perfil e remove os dados locais de navegação. Sua conta no jogo e as preferências do deck são preservadas.",
        "Clearing this profile signs you out and removes local browsing data. Your game account and deck preferences stay intact.");
    public string SettingsClearData => Choose("Limpar dados locais…", "Clear local data…");
    public string SettingsHuntTitle => Choose("/hunt para PokeIdle", "/hunt for PokeIdle");
    public string SettingsHuntBlocked => Choose("Bloqueada  ·  Nenhuma versão instalada", "Blocked  ·  No version installed");
    public string SettingsHuntNotice => Choose(
        "A versão 1.0.33 pode enviar dados do jogo a um serviço externo. O deck mantém as extensões desativadas. Para receber recomendações locais e independentes, clique em Caças na barra superior.",
        "Version 1.0.33 can send gameplay measurements to an external service. The deck keeps extensions disabled. Use Hunts on the toolbar for independent, local recommendations.");
    public string SettingsHuntPreferences => Choose("Apenas preferências locais", "Saved preferences only");
    public string SettingsHuntInterest => Choose(
        "Lembrar o interesse na /hunt para os perfis selecionados",
        "Remember interest in /hunt for selected accounts");
    public string SettingsHuntReview => Choose(
        "Essas preferências não instalam nem executam código. Uma futura ativação exigirá análise e nova confirmação. Consulte docs/hunt-review.md.",
        "These preferences never install or run code. Any future activation will require review and a new confirmation. See docs/hunt-review.md.");
    public string SettingsDescription => Choose(
        "Aplicativo independente para até quatro perfis do PokeIdle, sem vínculo oficial com o jogo ou com o desenvolvedor da extensão /hunt.",
        "An independent desktop workspace for up to four PokeIdle profiles. This project is not affiliated with the game or the /hunt publisher.");
    public string SettingsLocalProfiles => Choose("Perfis locais", "Local profiles");
    public string SettingsPrivacy => Choose(
        "Entre na sua conta diretamente em pokeidle.io. Acessos externos e janelas pop-up são bloqueados. O deck não lê suas credenciais nem os dados da sessão.",
        "Sign in directly on pokeidle.io. External logins and pop-ups are blocked. The deck does not read your credentials or session data.");
    public string SettingsShortcuts => Choose(
        "F11 alterna a tela cheia. Clique no nome de um perfil para editar as preferências ou na porcentagem do zoom para voltar ao padrão geral.",
        "F11 toggles full screen. Click an account name in a pane to edit its preferences. Click the zoom percentage to follow the global default.");

    public string PerfSystem => Choose("   Sistema ", "   System ");
    public string PerfHistory => Choose("Há 60 s", "60 s ago");
    public string PerfNow => Choose("Agora", "Now");
    public string PerfPhysicalMemory => Choose("Memória física", "Physical memory");
    public string PerfAvailable => Choose("Disponível", "Available");
    public string PerfInUse => Choose("Em uso", "In use");
    public string PerfRamEstimate => Choose("RAM estimada do deck.", "Deck RAM is an estimate.");
    public string PerfRamEstimateHint => Choose(
        "A soma por processo pode contar a mesma memória compartilhada mais de uma vez.",
        "Summed working sets may count shared memory more than once.");
    public string PerfShowDetails => Choose("Mostrar detalhes de desempenho", "Show performance details");
    public string PerfHideDetails => Choose("Ocultar detalhes de desempenho", "Hide performance details");
    public string PerfTitle => Choose("Desempenho", "Performance");
    public string PerfActive => Choose("Ativos", "Active");
    public string PerfOpenAccounts => Choose("Perfis abertos", "Open accounts");
    public string PerfProcesses => Choose("Processos", "Processes");
    public string PerfProcessesHint => Choose(
        "Processos do deck e do WebView2 associados a ele",
        "Deck and associated WebView2 processes");
    public string PerfUptime => Choose("Tempo", "Uptime");
    public string PerfUptimeHint => Choose("Tempo desde a abertura do deck", "Time since the deck started");
    public string PerfDeckCpu => Choose("CPU do deck", "Deck CPU");
    public string PerfCpuHint => Choose(
        "CPU do deck nos últimos 60 segundos, de 0 a 100%",
        "Deck CPU over the last 60 seconds, 0–100%");
    public string PerfRamHint => Choose(
        "Memória estimada do deck, incluindo o WebView2",
        "Estimated deck memory including WebView2");
}
