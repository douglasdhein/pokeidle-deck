# pokeidle-deck

O **pokeidle-deck** reúne até **quatro contas do [PokeIdle](https://pokeidle.io/app)** em uma janela do Windows. Cada conta tem seu próprio perfil de navegação. Acompanhe as contas lado a lado, compare caças para o Pokémon em campo e veja quanto falta para o próximo voto.

## Como executar no Windows

[**Baixar pokeidle-deck para Windows x64 (ZIP)**](https://github.com/douglasdhein/pokeidle-deck/releases/latest/download/pokeidle-deck-win-x64.zip) · [Notas da versão e SHA-256](https://github.com/douglasdhein/pokeidle-deck/releases/latest)

1. Clique com o botão direito no ZIP e selecione **Extrair tudo**.
2. Abra **pokeidle-deck.exe** na pasta extraída. Mantenha os arquivos juntos.
3. Faça login no formulário do PokeIdle. Use o **+** na barra superior para abrir outro perfil.

O ZIP já inclui o .NET 10. Para jogar, você precisa de internet e do [WebView2 Runtime Evergreen](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/). Antes de usar várias contas, confira as [regras do jogo](https://pokeidle.io/terms).

## Recursos

| Recurso | Como usar |
| --- | --- |
| **Visualização** | Use **Grade** ou **Colunas** para ver várias contas. Em **Foco**, selecione uma na barra superior. As demais continuam abertas. |
| **Voto diário** | Apenas em **Foco**, o calendário mostra o tempo restante da conta selecionada (como **1h 34m**) ou **Disponível**, mesmo com o painel de votação fechado. O voto é manual. |
| **Idioma** | Use o globo **PT/EN** ao lado de **Caças** para alternar entre português do Brasil (padrão) e inglês. O deck aplica a escolha na hora, inclusive no Assistente de caça, e salva a preferência. O jogo tem idioma próprio. |
| **Controles por conta** | Edite o apelido, recarregue a página ou ajuste o volume e o zoom (40% a 200%). O botão de som na barra superior silencia todas as contas. |
| **Janela** | Use `F11` para alternar a tela cheia. O deck lembra a posição, o tamanho e se a janela estava maximizada ou em tela cheia. Em **Configurações → Geral**, escolha quais perfis abrir ao iniciar. |
| **Desempenho** | O rodapé mostra o consumo total de CPU e memória do deck, perfis ativos, processos e tempo de execução. Clique para ver os gráficos dos últimos 60 segundos. |

## Como escolher uma caça

1. Selecione a conta na janela principal e clique em **Caças → Do jogo**. O **Assistente de caça** (Hunt Advisor) identifica o Pokémon em campo e monta a lista mesmo com o mapa fechado.
2. Escolha **XP / h**, **Ouro / h**, **Shiny / h** ou **Equilíbrio** entre XP e ouro. Para buscar ouro em Johto, por exemplo, selecione **Ouro / h** e **Johto**. Mantenha **Só liberadas** para respeitar o nível do treinador.
3. Compare os ganhos estimados, os abates por hora e o **risco**, que indica a porcentagem de vida que o Pokémon pode perder por combate. Inicie a caça no jogo.

Para comparar seus próprios resultados, use **Estimativas** ou **Partidas** e clique em **Salvar perfil**. As recomendações automáticas ficam apenas na memória.

## Privacidade

O deck é independente e não tem telemetria. O assistente e o contador usam dados já carregados pelo jogo. Os cálculos são locais, sem envio de resultados a servidores nem ações automáticas no jogo. A extensão **/hunt** fica desativada. Evite compartilhar a pasta `%LOCALAPPDATA%\pokeidle-deck`, que contém os perfis e as configurações.

## Como compilar o projeto

Para desenvolver o app no Windows x64, instale o [SDK do .NET 10 x64](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0) e o [Git para Windows](https://git-scm.com/install/windows). Execute no PowerShell uma linha por vez.

```powershell
git clone https://github.com/douglasdhein/pokeidle-deck.git
Set-Location .\pokeidle-deck
dotnet restore pokeidle-deck.slnx --locked-mode
dotnet build pokeidle-deck.slnx -c Release --no-restore
.\src\PokeIdleDeck\bin\Release\net10.0-windows\win-x64\pokeidle-deck.exe
```

Para atualizar o código, feche o app, execute `git pull --ff-only` na raiz do projeto e repita os comandos a partir de `dotnet restore`.

[Guia de uso](docs/guide.md) · [Solução de problemas](docs/guide.md#solução-de-problemas) · [Testes e compilação](docs/guide.md#desenvolvimento) · [Segurança e privacidade](SECURITY.md)
