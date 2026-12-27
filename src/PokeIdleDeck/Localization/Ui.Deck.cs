namespace PokeIdleDeck;

public sealed partial class Ui
{
    public string Restore => Choose("Restaurar", "Restore");
    public string AdvisorTip => Choose("Ver as melhores caças para o Pokémon em campo neste perfil", "Find the best hunts for the active Pokémon in this slot");
    public string HuntsButton => Choose("Caças", "Hunts");
    public string NextVote => Choose("Próximo voto diário", "Next daily vote");
    public string MuteAll => Choose("Silenciar todas as contas", "Mute all accounts");
    public string UnmuteAll => Choose("Restaurar o áudio das contas", "Restore account audio");
    public string SettingsButton => Choose("Configurações e informações", "Settings and about");
    public string Fullscreen => Choose("Tela cheia (F11)", "Full screen (F11)");
    public string Minimize => Choose("Minimizar", "Minimize");
    public string Maximize => Choose("Maximizar", "Maximize");
    public string Exit => Choose("Sair", "Exit");
    public string GridTip => Choose("Exibir em grade", "Grid view");
    public string ColumnsTip => Choose("Exibir em colunas", "Columns view");
    public string FocusTip => Choose("Exibir uma conta por vez", "Focus view");
    public string ExitFull => Choose("Sair da tela cheia (F11)", "Exit full screen (F11)");
    public string OpenProfile => Choose("Abra um perfil do jogo", "Open a game profile");
    public string EmptyDescription => Choose("Escolha um perfil acima para entrar no pokeidle.io. Cada perfil mantém seus próprios dados de navegação neste computador.", "Choose a slot above to sign in directly at pokeidle.io. Each slot keeps its own browsing data on this PC.");
    public string OpenFirst => Choose("Abrir primeira conta", "Open first account");
    public string ToggleMute => Choose("Silenciar ou reativar o áudio da conta", "Toggle account mute");
    public string Volume => Choose("Volume da conta", "Account volume");
    public string ZoomOut => Choose("Diminuir zoom", "Zoom out");
    public string ZoomIn => Choose("Aumentar zoom", "Zoom in");
    public string ResetZoom => Choose("Restaurar zoom padrão", "Reset to default zoom");
    public string Reload => Choose("Recarregar página", "Reload page");
    public string FocusAccount => Choose("Colocar conta em foco", "Focus account");
    public string CloseAccount => Choose("Fechar conta", "Close account");
    public string EditAccount => Choose("Editar configurações da conta", "Edit account settings");
    public string Dismiss => Choose("Dispensar aviso", "Dismiss");
}
