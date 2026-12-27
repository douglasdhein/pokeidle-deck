# pokeidle-deck

O **pokeidle-deck** é um aplicativo para Windows que reúne até **quatro perfis independentes do [PokeIdle](https://pokeidle.io/app)** em uma única janela. Você pode acompanhar as contas lado a lado, ampliar uma delas sem fechar as outras e controlar o som e o zoom de cada painel.

O **Assistente de caça** (Hunt Advisor) identifica o Pokémon em campo na conta em foco e compara os locais de caça disponíveis. Você escolhe se quer priorizar experiência, ouro, encontros com Pokémon shiny ou um equilíbrio entre experiência e ouro. O cálculo é local e você decide onde caçar.

[Como executar](#como-executar) · [Contas e janela](#contas-e-janela) · [Recomendações de caça](#recomendações-de-caça) · [Desempenho](#desempenho) · [Dados locais](#dados-locais) · [Solução de problemas](#solução-de-problemas) · [Desenvolvimento](#desenvolvimento)

## Como executar

O repositório contém o código-fonte. Para usar a versão atual, compile o aplicativo no próprio computador seguindo os passos abaixo.

### 1. Prepare o Windows

Você precisa do **Windows x64** e de internet para baixar as dependências e acessar o jogo.

| Componente | O que escolher |
| --- | --- |
| [SDK do .NET 10](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0) | Escolha o SDK para Windows x64 em **Criar aplicativos**. Ele já inclui o .NET 10 Desktop Runtime. |
| [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/) | Se ainda não estiver instalado, escolha o **Bootstrapper Evergreen** ou o instalador autônomo Evergreen x64. |
| [Git para Windows](https://git-scm.com/install/windows) | Permite baixar e atualizar o código pelo PowerShell. É opcional se você baixar o ZIP. |

### 2. Baixe o código

Abra o **PowerShell** na pasta onde deseja guardar o projeto.

```powershell
git clone https://github.com/douglasdhein/pokeidle-deck.git
Set-Location .\pokeidle-deck
```

Se preferir o ZIP, clique em **Code → Download ZIP** no GitHub, extraia todo o conteúdo e abra o PowerShell na pasta que contém o arquivo `pokeidle-deck.slnx`. Continue no passo 3.

### 3. Compile e abra o aplicativo

Execute uma linha por vez para baixar as dependências, compilar a solução e abrir o deck. O Visual Studio é opcional.

```powershell
dotnet restore pokeidle-deck.slnx --locked-mode
dotnet build pokeidle-deck.slnx -c Release --no-restore
.\src\PokeIdleDeck\bin\Release\net10.0-windows\win-x64\pokeidle-deck.exe
```

**Nas próximas vezes**, abra `pokeidle-deck.exe` na pasta indicada ou crie um atalho para ele. Mantenha o executável junto dos demais arquivos. Para atualizar uma cópia baixada com Git, feche o aplicativo, execute `git pull --ff-only` na raiz do projeto e repita o passo 3.

<details>
<summary>Já tenho uma pasta com o aplicativo compilado</summary>

Instale o [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/pt-br/download/dotnet/10.0) e o [WebView2 Evergreen Runtime](https://developer.microsoft.com/pt-br/microsoft-edge/webview2/). Extraia ou copie a pasta completa para um local com permissão de gravação e abra `pokeidle-deck.exe`. Nesse caso, você pode dispensar o SDK e o Git.

O projeto ainda não oferece instalador nem atualização automática.

</details>

### 4. Entre no jogo

Na primeira execução, o perfil 1 abre a página do PokeIdle em modo de grade, com zoom de 100% e o monitor de desempenho ativo. Faça login diretamente no formulário do jogo com seu e-mail ou nome de usuário. Para abrir outra conta, clique no **+** de uma posição livre na barra superior.

> [!IMPORTANT]
> Consulte as [regras do PokeIdle](https://pokeidle.io/terms) antes de usar várias contas. Confira os limites por pessoa e por rede, considere os demais jogadores na mesma rede e vincule suas contas no grupo do jogo (**Link Group**). O deck não detecta contas abertas em outros dispositivos ou navegadores.

## Contas e janela

Para mudar o idioma, clique no botão com o globo e a sigla **PT** ou **EN**, ao lado de **Caças** (Hunts) na barra superior. Escolha **Português (Brasil)**, o idioma padrão, ou **English**. A mudança é imediata, inclusive no Assistente de caça, e o deck salva a preferência neste computador. O site do PokeIdle mantém sua própria configuração de idioma.

Cada posição numerada mantém seu próprio perfil de navegação, com sessão e preferências separadas. Fechar o painel preserva o perfil. A duração do login depende do jogo.

### Modos de visualização

| Modo | Como os painéis ficam organizados |
| --- | --- |
| **Grade** (Grid) | Distribui os perfis em até duas linhas e duas colunas. Com dois perfis e a janela na vertical, um fica acima do outro. Com três, o terceiro ocupa toda a linha inferior. |
| **Colunas** (Columns) | Coloca todos os perfis abertos lado a lado. |
| **Foco** (Focus) | Exibe uma conta por vez. Clique em outro perfil na barra superior para alternar. Os demais continuam abertos em segundo plano. |

Trocar de modo mantém as páginas carregadas. O navegador pode reduzir a atividade de páginas em segundo plano.

- **Próximo voto** — no modo **Foco**, um calendário no cabeçalho da conta mostra o tempo até o próximo voto, por exemplo, **1h 34m**. Ao terminar a contagem, aparece **Disponível**. A indicação acompanha a conta selecionada, inclusive em tela cheia, e fica oculta em Grade e Colunas.
- **Estado do perfil** — o sinal de **+** indica um perfil fechado. O ponto âmbar indica carregamento, o ponto vermelho suave indica que a página carregou e o triângulo sinaliza uma falha. Passe o mouse sobre o perfil para ver o estado. O indicador **Pronto** (Ready) confirma o carregamento da página, sem verificar o login.
- **Controles do painel** — clique no nome da conta para editar o apelido local, de até 24 caracteres. A barra também permite recarregar a página, colocar a conta em foco e fechar o painel. Em janelas estreitas, acesse os ajustes pela engrenagem em **Configurações → Perfis** (Settings → Accounts).
- **Zoom** — use **−** e **+** para ajustar de 40% a 200%, em passos de 5 pontos percentuais. Clique na porcentagem ou em **Usar padrão** para voltar a seguir o valor geral.
- **Áudio** — ajuste o volume de cada conta de 0% a 100% ou silencie apenas aquele painel. O botão de som da barra superior silencia todas as contas e preserva os ajustes individuais. O volume principal do Windows permanece igual. Alguns dispositivos ou sessões de áudio compartilhadas podem limitar o ajuste individual.

### Como o contador de votos funciona

O deck usa o tempo de espera que o jogo já carregou e desconta o tempo transcorrido desde a última atualização. O calendário funciona com o painel de votação fechado. Se o jogo mudar a forma de fornecer esses dados, abra o painel de votos no próprio jogo para que o deck tente usar o tempo exibido ali. Sem uma leitura válida, o indicador fica oculto.

A contagem é local e independente do Assistente de caça e do monitor de desempenho. Ao fechar ou recarregar o perfil, o deck descarta o prazo anterior. O voto continua manual e o contador não acessa o IdleHub nem consulta servidores.

### Inicialização e tamanho da janela

Em **Configurações → Geral**, escolha o modo de visualização inicial, o zoom padrão, o som geral e a exibição do monitor de desempenho. Trocar a visualização pela barra superior vale para a sessão atual. Em **Perfis ao iniciar**, escolha quais perfis abrir na próxima execução.

| Opção | Efeito |
| --- | --- |
| **Restaurar** (Restore) | Reabre os perfis que estavam abertos ao sair. |
| **Selecionados** (Selected) | Abre os perfis marcados em **Configurações → Perfis → Abrir no modo Selecionados**. |
| **Vazio** (Empty) | Abre a janela com todos os perfis fechados. |

Dê um clique duplo na barra de título para maximizar ou restaurar a janela. Use **F11** ou o ícone de setas diagonais para alternar a tela cheia. Nesse modo, a barra principal fica oculta e o seletor de perfis continua acessível. **Esc** também sai da tela cheia.

Ao fechar o deck, ele guarda a posição, o tamanho e o modo da janela. Se você sair com a janela maximizada, ela reabre maximizada e mantém o tamanho anterior para quando você clicar em restaurar. O deck também lembra se estava em tela cheia. Se fechar a janela minimizada, o deck recupera o último modo visível. Se um monitor for desconectado, a janela é ajustada à área disponível.

## Recomendações de caça

### Como encontrar a melhor caça para a conta em foco

1. Selecione a conta no deck e deixe o Pokémon desejado em campo. Você pode manter o mapa fechado.
2. Clique em **Caças**. A aba **Do jogo** (From game) usa os dados de combate e o catálogo já carregados pelo jogo. Confira no cabeçalho a conta, o Pokémon, o nível dele e o nível do treinador.
3. Escolha um objetivo na tabela abaixo. Use **Todos os mapas** para comparar regiões ou selecione um mapa. Cada botão mostra o melhor resultado da região para o objetivo escolhido.
4. Confira a recomendação em destaque e a lista ordenada. Quando há mais de uma opção, o painel indica a vantagem sobre a segunda colocada ou sinaliza o empate. Ao decidir onde caçar, inicie a caça no jogo.

| Objetivo | O que o painel prioriza |
| --- | --- |
| Experiência (**XP / h**) | Experiência que o Pokémon em campo pode ganhar por hora. |
| **Ouro / h** (Gold / h) | Quantidade de ouro estimada por hora. |
| Shiny (**Shiny / h**) | Encontros esperados por hora com base na chance básica por abate elegível. |
| **Equilíbrio** (Balanced) | Média do desempenho relativo em XP e ouro. Se uma caça rende 100% do melhor XP e 80% do melhor ouro, recebe 90 pontos. |

O filtro **Só liberadas** (Unlocked only) começa ativado e considera o nível do treinador. Desmarque-o para planejar caças de níveis superiores. Por exemplo, para comparar o ganho de ouro nas áreas já liberadas de Johto, escolha **Ouro / h**, clique em **Johto** e mantenha o filtro ativo.

A lista acompanha a conta selecionada em **Grade**, **Colunas** e **Foco**. Para trocar de conta, use a janela principal. Ao trocar o Pokémon em campo, aguarde a atualização automática, que ocorre em geral a cada três segundos. A leitura exige que o painel do jogo e o assistente estejam visíveis, com uma das duas janelas ativa. Fechar o assistente ou recarregar a página descarta os resultados automáticos.

### Como interpretar a lista

- **Abates por hora** indicam quantos oponentes o Pokémon deve derrotar no período, considerando o ritmo de combate, o deslocamento e o tempo até o próximo alvo.
- **Risco** é a estimativa de quanto da vida máxima o Pokémon perde por combate. Um risco de 20% representa cerca de um quinto da barra de vida por luta. A probabilidade de morrer depende de outros fatores, como a cura.
- **Shiny por hora** considera uma tentativa por abate elegível. A projeção exclui bônus de atração, garantias por tentativas acumuladas e a chance de concluir a captura. Outland fica fora da classificação automática desse objetivo.
- **Traço (—)** indica um dado ausente ou uma estimativa indisponível. Combates letais, inimigos imunes e confrontos que ultrapassam o limite da simulação aparecem ao final, sem classificação.

<details>
<summary>Como o deck calcula as estimativas</summary>

O deck usa as taxas de XP do Pokémon e de ouro fornecidas pelo [analisador do jogo](https://pokeidle.io/hunt-analyser.mjs) para um abate em um golpe, com os bônus reconhecidos. Em seguida, simula 32 combates consecutivos contra cada espécie, um alvo por vez. O cálculo considera dano, intervalo entre ataques, recarga dos golpes, tipos, IV de velocidade e efeitos sazonais. Em áreas com várias espécies, considera o peso de cada uma nos pontos de surgimento e o tempo dos confrontos.

Cada luta começa com a vida cheia. O cálculo considera um contra-ataque no contato e outro a cada 1,4 segundo. O limite é de 128 golpes por luta. O modelo usa IVs médios dos oponentes e deixa de fora cura, ataques em área, movimentação em grupo e alguns bônus especiais. Os resultados reais podem variar.

No modo equilibrado, cada métrica é comparada ao melhor valor positivo entre as caças elegíveis. Taxas iguais ou inferiores a zero rendem zero pontos. Se nenhuma caça tiver valor positivo para uma métrica, ela sai da média. Os botões de mapa usam a escala geral e a lista é recalculada ao selecionar uma região.

As [notas da comunidade sobre combate](https://github.com/PatrickKenji/BookIdle-releases/blob/main/docs/pokeidle-notes.md) e o [guia de Pokémon shiny](https://pokeidle.blog.br/shiny-pokeidle/) ajudam a entender as mecânicas usadas nas projeções.

</details>

### Comparações manuais e registros de partidas

Para comparar resultados próprios, escolha **Estimativas** ou **Partidas**. As duas listas funcionam sem conexão e ficam separadas. A leitura automática pausa durante o uso dessas abas. Para retomá-la, clique em **Do jogo** ou em **Caças** na barra principal.

| Aba | O que informar | Como o deck compara |
| --- | --- | --- |
| **Estimativas** (Estimates) | Nome do alvo, XP por hora e ouro por hora. | Uma nova estimativa substitui a anterior para o mesmo alvo e mapa. |
| **Partidas** (Recorded runs) | Nome do alvo, minutos jogados, XP total e ouro total. | Para o mesmo alvo e mapa, soma os ganhos e divide pelo tempo total em horas. O filtro **Sem mortes** exige que todas as partidas tenham zero mortes registradas. |

Use o **lápis** para renomear a configuração, o **+** para criar outra e a **lixeira** para excluir uma configuração e suas duas listas. Separe os resultados por Pokémon, nível ou conjunto de bônus. Se mudar de conta com um formulário aberto, a edição permanece vinculada à conta de origem até você concluir ou cancelar.

- Use **Adicionar caça** para incluir um registro. Os campos de mapa, abates, risco, shinies e mortes são opcionais, conforme a aba. Há atalhos para Kanto, Outland, Johto, Hoenn e Sinnoh. Você também pode digitar o nome de outro mapa.
- Clique em **Registros** para consultar os dados ou remover um registro por vez. Use **Classificação** para voltar à comparação e **Limpar lista** para apagar, após confirmação, os registros da aba atual em todos os mapas daquela configuração.
- **Salvar perfil** grava todas as configurações e os registros manuais daquele perfil no computador. Sem salvar, você pode fechar o assistente e continuar a comparação até encerrar o deck. Salve novamente após alterações ou exclusões. Os rascunhos e as recomendações automáticas ficam fora do arquivo. Cada perfil aceita até 24 configurações, com até 200 registros por lista.

<details>
<summary>Como inserir várias caças de uma vez</summary>

Em **Adicionar caça**, marque **Em lote** e cole uma linha por caça, sem cabeçalho. Separe os campos por ponto e vírgula ou tabulação. Os exemplos usam dados fictícios.

**Estimativas por hora** seguem a ordem `Caça;Mapa;XP/h;Ouro/h;Abates/h;Risco;Shiny/h`. Use cada combinação de alvo e mapa uma única vez por lote.

```text
Bellsprout;Kanto;120K;40K;300;5%;1/1000
Caterpie;Kanto;105K;52K;340;3%;0,34
```

**Partidas registradas** seguem a ordem `Caça;Mapa;Minutos;XP;Ouro;Abates;Risco;Shinies;Mortes`. A última coluna é opcional.

```text
Bellsprout;Kanto;30;60K;20K;150;5%;0;0
Bellsprout;Kanto;15;30K;10K;75;4%;0;0
```

Essas duas partidas somam 90 mil de XP em 45 minutos, o que corresponde a 120 mil de XP por hora.

- Use ponto ou vírgula nas casas decimais, sem separador de milhar. XP, ouro e abates aceitam `K` (mil), `M` (milhão) e `B` (bilhão). Valores negativos de ouro representam prejuízo.
- Deixe em branco os campos opcionais que não souber preencher. Zero é um valor conhecido. Em partidas agrupadas, o painel mostra o maior risco informado. Se faltar risco, abates ou shinies em qualquer partida, a respectiva métrica fica desconhecida para o grupo.
- Em estimativas, informe a taxa de shiny por hora ou uma chance por abate no formato `1/N`, junto dos abates por hora. Por exemplo, 300 abates por hora com chance de `1/1000` resultam em 0,3 encontro por hora. Nas partidas, informe o total observado. Caças sem esses dados ficam fora da classificação por shiny.
- Os formatos curtos `Alvo;XP/h;Ouro/h` e `Alvo;Minutos;XP;Ouro;Mortes` também funcionam.

</details>

### Retratos dos Pokémon

O painel procura os retratos pelo nome e pela forma do Pokémon. Quando falta uma imagem, aparece o ícone do deck. Para adicionar imagens autorizadas, crie a pasta `Portraits` ao lado de `pokeidle-deck.exe`, salve os arquivos nela e reabra o assistente. Use nomes como `wormadam-trash.png` e PNGs de até **128 × 128 pixels** e **64 KiB**.

O pacote opcional de desenvolvimento `artifacts/HuntPortraits.zip`, preparado a partir dos [ícones de TheArtificial](https://github.com/TheArtificial/pokemon-icons/tree/132142217e40990f694142d9efb28ecde1e2976e), fica fora do repositório e da pasta gerada por `dotnet publish`.

## Desempenho

Clique em **Desempenho** (Performance) no rodapé para expandir os gráficos dos últimos 60 segundos. O painel atualiza as medições aproximadamente uma vez por segundo e mantém o histórico em memória. Para ocultá-lo, desmarque **Configurações → Geral → Exibir monitor de desempenho**.

| Indicador | O que mostra |
| --- | --- |
| **CPU do deck** | Parcela da capacidade total de processamento usada pelo deck e pelos processos associados do WebView2. O valor aparece a partir da segunda amostra. |
| **RAM** | Memória estimada do conjunto de processos. Páginas de memória compartilhadas podem entrar na soma mais de uma vez. |
| **Ativos** | Perfis abertos, inclusive em segundo plano, independentemente do estado do login. |
| **Processos** | Aplicativo e processos associados do navegador que puderam ser medidos. |
| **Tempo** | Tempo desde o início da execução atual. |

A visão expandida compara CPU e RAM do deck com as do Windows e mostra a memória física total, em uso e disponível. O consumo é agregado para todos os perfis. Em sistemas com mais de 64 processadores lógicos, o painel omite a leitura de CPU do sistema.

## Dados locais

Cole `%LOCALAPPDATA%\pokeidle-deck` na barra de endereços do Explorador de Arquivos para abrir a pasta de dados. O deck permite uma instância por pasta de configurações.

| Arquivo ou pasta | Conteúdo |
| --- | --- |
| `settings.json` | Idioma do aplicativo, preferências gerais e por perfil, apelidos, contas abertas, posição, tamanho e modo da janela. |
| `Profiles\Slot-1` a `Profiles\Slot-4` | Dados de navegação gerenciados pelo WebView2. Renomear um perfil mantém a mesma pasta. |
| `Hunts\Slot-1.json` a `Hunts\Slot-4.json` | Comparações manuais gravadas com **Salvar perfil**. |
| `deck.lock` | Controle de uso da pasta enquanto o aplicativo está aberto. |

**Para limpar um perfil**, abra **Configurações → Perfis**, selecione a posição e confirme **Limpar dados locais…**. O deck fecha o painel e limpa os dados de navegação, incluindo cookies e armazenamento do site. A conta no jogo, as preferências e o arquivo de caças são preservados.

**Para apagar as comparações salvas**, use **Excluir arquivo salvo** no Assistente de caça e confirme. Os registros daquela sessão continuam disponíveis na memória até você sair do deck.

### Privacidade e extensão /hunt

O deck abre o jogo pelo WebView2. Ele não tem servidor próprio nem telemetria. O Assistente de caça faz os cálculos no computador. A leitura se limita aos dados de caça da conta em foco, como Pokémon ativo, atributos, golpes, nível, bônus, catálogo e regras de combate. O assistente não lê senhas, chat, cookies ou tráfego, não envia os resultados a servidores externos e não executa ações no jogo. O próprio PokeIdle continua se comunicando com seus servidores.

A extensão de terceiros **/hunt** permanece bloqueada. As opções em **Configurações → /hunt** apenas registram uma preferência local. O botão **Caças** funciona de forma independente. A [análise da extensão](docs/hunt-review.md) documenta o envio de medições de jogo identificado no código da versão 1.0.33.

Proteja a pasta de dados e evite compartilhar perfis, arquivos de configuração ou imagens com dados da conta. Consulte os [detalhes de segurança e privacidade](SECURITY.md).

## Solução de problemas

| Situação | O que fazer |
| --- | --- |
| O PowerShell não reconhece `dotnet` ou o projeto não compila. | Instale o SDK do .NET 10 x64, reabra o PowerShell e confira `dotnet --list-sdks`. Execute os comandos na pasta de `pokeidle-deck.slnx`. Feche o deck antes de recompilar. |
| O deck avisa que já está aberto ou que a pasta está indisponível. | Procure a janela na barra de tarefas e confira se o usuário do Windows tem acesso à pasta de dados. |
| O jogo não carrega. | Verifique a conexão e a instalação do WebView2 Evergreen. Use **Recarregar página** no painel. Em **Configurações → Sobre**, consulte as versões do aplicativo e do WebView2. |
| O login externo não abre. | Use o formulário do próprio PokeIdle. O deck bloqueia navegação externa, janelas adicionais e downloads. |
| O deck iniciou sem abrir nenhum perfil. | Confira o modo de inicialização. Se as preferências estiverem ilegíveis, o deck avisa e inicia com os perfis fechados, preservando os dados de navegação. |
| O assistente não mostra resultados. | Confirme a conta em foco, o Pokémon em campo e a aba **Do jogo**. Mantenha as duas janelas visíveis, escolha **Todos os mapas** e confira o objetivo e o filtro de nível. |
| O catálogo aparece incompleto ou indisponível. | Mudanças no jogo podem afetar a leitura. Se o catálogo estiver indisponível, abra **Mapa → Lista** no jogo e passe o mouse sobre os alvos. O assistente compara as prévias visíveis com XP e ouro enquanto o mapa estiver aberto. Use **Reiniciar lista** ao mudar de Pokémon ou bônus. |

## Desenvolvimento

O aplicativo usa **C#, WPF e .NET 10**. O SDK oficial do WebView2 é a única dependência NuGet de produção.

- [Modelos](src/PokeIdleDeck/Models) definem as preferências e os dados da janela.
- [Modelos de apresentação](src/PokeIdleDeck/ViewModels) controlam a seleção de contas, a organização dos painéis e as comparações de caça.
- [Telas](src/PokeIdleDeck/Views) reúnem as janelas WPF, os painéis, os controles e os gráficos.
- [Serviços](src/PokeIdleDeck/Services) gerenciam o WebView2, a navegação, os arquivos JSON, as estimativas de caça, o áudio e o desempenho.
- [Testes](tests/PokeIdleDeck.Tests) usam xUnit para verificar regras e integração com o Windows.

Consulte também o [registro de validação](docs/validation.md) e as [convenções de manutenção](AGENTS.md).

Após a compilação do passo 3, execute os comandos abaixo na raiz do repositório para rodar os testes locais, consultar os avisos de vulnerabilidades das dependências e gerar uma pasta de distribuição local.

```powershell
dotnet test pokeidle-deck.slnx -c Release --no-build --no-restore
dotnet package list --project pokeidle-deck.slnx --include-transitive --vulnerable --no-restore
dotnet publish src/PokeIdleDeck/PokeIdleDeck.csproj -c Release -r win-x64 --self-contained false --no-restore -o artifacts/win-x64
```

O último comando gera `artifacts\win-x64\pokeidle-deck.exe` e os arquivos de suporte. Essa compilação depende do .NET 10 Desktop Runtime x64 e do WebView2 Evergreen no computador de destino.

<details>
<summary>Teste opcional com o WebView2 e a página pública do jogo</summary>

A execução padrão dos testes dispensa contas e acesso ao jogo. O teste de integração requer uma sessão gráfica do Windows com internet e abre a página pública em quatro perfis temporários, sem fazer login. Ele verifica o isolamento dos perfis, a alternância de visualizações, a restauração da janela, os controles de áudio e zoom, a limpeza de dados e o assistente de caça.

```powershell
$env:POKEIDLE_LIVE_TEST = '1'
try {
    dotnet test pokeidle-deck.slnx -c Release --no-build --no-restore
} finally {
    Remove-Item Env:POKEIDLE_LIVE_TEST
}
```

</details>

O pokeidle-deck é um projeto independente, sem vínculo oficial com o PokeIdle ou com o desenvolvedor da extensão /hunt.
