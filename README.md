# WinTools

Um hub de atalhos para o Windows que fica na bandeja do sistema. Com um clique ou uma tecla de atalho você troca o modo de exibição dos monitores e o dispositivo de saída de áudio.

Feito em WPF (.NET 10) com o visual Fluent do Windows 11: fundo Mica, tema claro/escuro automático e a cor de destaque do sistema.

## Ferramentas

| Ferramenta | O que faz | Atalho padrão |
|---|---|---|
| **Modo de exibição** | Alterna entre *só a tela 1* e *estender*, como o `Win+P`. | `Ctrl+Alt+D` |
| **Saída de áudio** | Lista as saídas ativas e troca a padrão com um clique. Também alterna entre dois favoritos (ex.: alto-falante ↔ fone). | `Ctrl+Alt+A` |
| **Desligar o computador** | Agenda o desligamento para daqui a 1, 2 ou 3 horas, com contagem regressiva e botão de cancelar. Usa o agendador do próprio Windows, então vale mesmo com o WinTools fechado. | — |

A saída de áudio é trocada para todas as funções do Windows (multimídia, console e comunicação), então jogos, música e Discord mudam juntos.

## Como usar

- O app inicia **minimizado na bandeja**, sem botão na barra de tarefas.
- **Clique esquerdo** no ícone abre o hub. O **clique direito** abre o menu rápido com as duas ferramentas.
- Fechar a janela (X) só esconde o hub. Para encerrar o app, use **Sair** no menu da bandeja.
- Em **Configurações** você liga ou desliga *Iniciar com o Windows*, muda os atalhos e escolhe os 2 favoritos de áudio. Sem favoritos escolhidos, o atalho alterna entre os dois primeiros dispositivos.
- Quando a troca é feita pela bandeja ou pelo atalho, aparece uma notificação do Windows confirmando.

## Instalação

Baixe o `WinTools-Setup-<versão>.exe` e execute.

- Instala só para o seu usuário, sem pedir senha de administrador.
- O .NET já vem dentro do instalador, então não é preciso instalar mais nada.
- A desinstalação fica em *Configurações do Windows → Aplicativos* e remove tudo, inclusive a entrada de iniciar com o Windows.

> O instalador não é assinado digitalmente. Na primeira execução o Windows SmartScreen pode avisar: clique em **Mais informações → Executar assim mesmo**.

Requisitos: Windows 10 (1809+) ou Windows 11, 64 bits.

## Compilar a partir do código

Requer o [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet run --project WinTools
```

Testes:

```bash
dotnet test
```

### Gerar o instalador

Requer o [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup`).

```bash
powershell -File installer/build.ps1
```

O instalador sai em `installer/Output/`. A versão vem de `<Version>` em `WinTools/WinTools.csproj`.

## Estrutura

```
WinTools/
  App.xaml.cs          inicialização, bandeja, ações compartilhadas, instância única
  MainWindow.xaml      o hub (Início e Configurações)
  Tools/
    DisplayTool.cs     SetDisplayConfig (mesma API do Win+P)
    AudioTool.cs       lista saídas (NAudio) e troca a padrão (IPolicyConfig)
    ShutdownTool.cs    desligamento agendado (shutdown.exe /s /t e /a)
  Infra/
    Hotkeys.cs         atalhos globais (RegisterHotKey)
    AutoStart.cs       iniciar com o Windows (chave Run do usuário)
    Settings.cs        %AppData%\WinTools\settings.json
  Assets/              ícone e o script que o gera (make-icon.ps1)
WinTools.Tests/        testes da lógica (alternância, nomes, atalhos)
installer/             script do Inno Setup e build.ps1
```

## Observações técnicas

- A troca do dispositivo de áudio padrão usa a interface COM `IPolicyConfig`. Ela não é documentada pela Microsoft, mas é estável desde o Windows 7 e é a mesma usada pelo SoundSwitch e pelo EarTrumpet. Se uma atualização do Windows quebrá-la, só essa função para; o resto do app continua funcionando.
- *Só a tela 1* usa `SDC_TOPOLOGY_INTERNAL`: em PCs de mesa é o monitor principal, em notebooks é a tela do próprio notebook.

## Tecnologias

[.NET 10](https://dotnet.microsoft.com/) · WPF · [WPF-UI](https://github.com/lepoco/wpfui) · [NAudio](https://github.com/naudio/NAudio) · [Inno Setup](https://jrsoftware.org/isinfo.php)
