# WinTools — Plano

Hub de ferramentas do Windows em WPF que fica na bandeja do sistema (system tray), com atalhos para ações rápidas.

## 0. Identidade visual

- **Nome:** WinTools (o primeiro nome, "Comuta", foi trocado).
- **Ícone:** quadrado arredondado azul `#2F6BFF` com um símbolo branco. O símbolo novo está em escolha; o atual são as setas ⇄.
- **Instalador:** `installer/build.ps1` gera `installer/Output/WinTools-Setup-<versão>.exe` (Inno Setup 6, por usuário, sem pedir admin, já com o .NET embutido).
- **Estilo:** Fluent do Windows 11, tema escuro com fundo Mica, cor de destaque do sistema (`#60CDFF` por padrão) e fonte Segoe UI Variable.
- **Mockup:** https://claude.ai/artifact/Ags4qnps8MSoHc1fkqnV7v. Tem 4 telas: Hub/Início, menu da bandeja + notificação, Configurações, e Nome e ícone.

## 1. Avaliação de viabilidade

| Ferramenta | Viável? | Como |
|---|---|---|
| Alternar modo de exibição (só a 1ª tela ↔ estender) | **Sim, nativo** | API Win32 `SetDisplayConfig` com `SDC_TOPOLOGY_INTERNAL` / `SDC_TOPOLOGY_EXTEND` (é o que o `Win+P` usa). Alternativa de 1 linha: `DisplaySwitch.exe /internal` ou `/extend`. |
| Alternar dispositivo de saída de áudio | **Sim, com API não documentada** | Listar dispositivos: Core Audio (`IMMDeviceEnumerator`). Trocar o padrão: interface COM `IPolicyConfig`. Ela não é documentada oficialmente, mas é a que SoundSwitch, EarTrumpet e o módulo `AudioDeviceCmdlets` usam há mais de 10 anos e funciona no Windows 10/11. |
| Iniciar minimizado na bandeja | Sim | Ícone na bandeja, sem janela ao iniciar e sem botão na barra de tarefas. |
| Iniciar com o Windows (configurável) | Sim | Valor em `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. Não precisa de admin. |
| Atalhos globais de teclado | Sim | Win32 `RegisterHotKey`. |

**Risco:** `IPolicyConfig` não é uma API pública. Uma atualização do Windows poderia quebrá-la (até hoje isso nunca aconteceu). Se quebrar, o resto do app continua funcionando e só a troca de áudio mostra erro.

## 2. Stack

- **.NET 10 (LTS)**, WPF, C#.
- **[WPF-UI](https://github.com/lepoco/wpfui)** (`WPF-UI`): visual Fluent do Windows 11 (fundo Mica, tema claro/escuro automático, controles modernos).
- Bandeja: `System.Windows.Forms.NotifyIcon` (já vem no .NET), com o menu sendo um `ContextMenu` do WPF estilizado pelo WPF-UI. O `NotifyIcon` do WPF-UI.Tray só se registra quando a janela é exibida, o que não funciona num app que inicia escondido.
- **NAudio** (`NAudio.Wasapi`): listar os dispositivos de áudio. A troca usa uma declaração própria de `IPolicyConfig` (~30 linhas de interop).
- Interop Win32 para display e hotkeys via `[LibraryImport]` (sem pacote extra).
- Configurações: um JSON em `%AppData%\WinTools\settings.json` (`System.Text.Json`).

## 3. Estrutura do projeto

```
WinTools/
  WinTools.csproj
  App.xaml / App.xaml.cs        # inicialização, instância única, bandeja, hotkeys
  MainWindow.xaml / .cs         # o hub (cards das ferramentas + configurações)
  Tools/
    DisplayTool.cs              # SetDisplayConfig + detectar o modo atual
    AudioTool.cs                # listar saídas, trocar a padrão (IPolicyConfig)
  Infra/
    Hotkeys.cs                  # RegisterHotKey / UnregisterHotKey
    Startup.cs                  # liga/desliga a chave Run no registro
    Settings.cs                 # carregar/salvar o JSON
  Assets/tray.ico
```

Sem MVVM framework, DI ou sistema de plugins por enquanto: são duas ferramentas. Code-behind simples; dá para refatorar quando houver 5+ ferramentas.

## 4. Comportamento

### App
- **Instância única** (`Mutex`): abrir de novo só mostra a janela que já está rodando.
- Ao iniciar: só cria o ícone da bandeja e não mostra a janela.
- Clique duplo no ícone abre o hub. Fechar (X) esconde a janela de novo, sem encerrar o app.
- Menu do botão direito na bandeja:
  - Alternar exibição (mostra o modo atual)
  - Saída de áudio ▸ lista de dispositivos (✓ no atual)
  - Abrir WinTools
  - Iniciar com o Windows ☐/☑
  - Sair

### Ferramenta 1 — Modo de exibição
- Um botão **"Alternar exibição"**: se só 1 monitor estiver ativo → estende; se mais de 1 → mostra só a tela principal (`SDC_TOPOLOGY_INTERNAL`).
- Detecção do modo atual: quantos monitores estão ativos (`QueryDisplayConfig` ou `GetSystemMetrics(SM_CMONITORS)`).
- Mais dois botões diretos: "Só tela 1" e "Estender".
- Atalho global configurável (padrão sugerido: `Ctrl+Alt+D`).

### Ferramenta 2 — Saída de áudio
- Lista os dispositivos de saída **ativos** (nome amigável + ícone) e destaca o padrão atual. Um clique define o padrão.
- O padrão é definido para as três funções (Console, Multimedia, Communications), assim Discord/jogos também mudam.
- **Alternar rápido**: o usuário marca 2 dispositivos favoritos (ex.: Alto-falante e Monitor/fone). Botão + atalho global (padrão sugerido: `Ctrl+Alt+A`) alternam entre os dois.
- A lista se atualiza quando um dispositivo é ligado ou desligado (`IMMNotificationClient`).
- Notificação curta (toast da bandeja) mostrando "Saída: Alto-falante".

### Configurações (`settings.json`)
```json
{
  "startWithWindows": true,
  "audioFavorites": ["{id-dispositivo-1}", "{id-dispositivo-2}"],
  "hotkeys": { "toggleDisplay": "Ctrl+Alt+D", "toggleAudio": "Ctrl+Alt+A" }
}
```
- Os favoritos são guardados pelo **ID** do dispositivo (não pelo nome), porque o nome pode se repetir ou mudar.
- "Iniciar com o Windows" grava `"<caminho do exe>" --minimized` na chave Run. O app sempre começa na bandeja de qualquer jeito.

## 5. Etapas de implementação

1. **Base**: projeto .NET 10 WPF + WPF-UI, janela Fluent (Mica), ícone de bandeja com menu, instância única, iniciar escondido, fechar = esconder.
2. **Display**: `DisplayTool` com interop `SetDisplayConfig`/`QueryDisplayConfig`. Botões no hub e no menu da bandeja.
3. **Áudio**: `AudioTool` (NAudio para listar + `IPolicyConfig` para trocar). Lista no hub, submenu na bandeja, favoritos e alternância.
4. **Hotkeys globais**: `RegisterHotKey` numa janela oculta (`HwndSource`). Atalhos editáveis nas configurações, com aviso se o atalho já estiver em uso.
5. **Configurações**: JSON + toggle "Iniciar com o Windows" (registro).
6. **Publicação**: `dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true` gera um único `.exe` (precisa do .NET Desktop Runtime 10 instalado). Para um exe que roda sem o runtime instalado, use `--self-contained true` (~70 MB).

## 6. Testes

- Teste unitário pequeno para a lógica de alternância (dado o estado atual, qual é o próximo dispositivo/modo) e para o parse dos atalhos (`"Ctrl+Alt+D"` → modificadores + tecla).
- Teste manual no hardware real: 2 monitores (estender ↔ só tela 1) e as 2 saídas de áudio (alto-falante ↔ monitor/fone).

## 7. Fora do escopo por enquanto

Clonar/duplicar telas, só a tela secundária, troca do microfone (entrada), volume por app, auto-update, instalador (MSIX/Inno Setup). Todos são fáceis de adicionar depois na mesma estrutura.
