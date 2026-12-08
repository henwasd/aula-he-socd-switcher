# AGENTS.md — Guia para Agentes (Antigravity)

Este repositório contém o **AULA HE SOCD & Profile Switcher**, um executável nativo para Windows (`AulaSocdSwitcher.exe`, ~42 KB, zero dependências externas) que alterna automaticamente o **SOCD** e perfis completos (incluindo LEDs por tecla e Game Mode) em teclados magnéticos **AULA / SONiX HE** via protocolo HID oficial (`0xAA`/`0x55`), tanto pelo **dongle 2.4GHz** quanto pelo **cabo USB**.

---

## 1. Estrutura do Projeto

- `src/AulaSocdSwitcher.csproj` — Projeto SDK-style `net48` (`WinExe`), sem pacotes NuGet externos.
- `src/HidProtocol.cs` — P/Invoke nativo (`setupapi.dll`, `hid.dll`, `kernel32.dll`), descoberta automática de dispositivos suportados e transferência em chunks `0xAA`/`0x55` com I/O overlapped + timeout.
- `src/ProfileManager.cs` — Captura de snapshots completos (`profiles/normal.json`, `profiles/cs2.json`), aplicação diferencial (envia apenas blocos alterados) e modo automático de fallback (detecta slots `pageType == 0x0B`).
- `src/ProcessMonitor.cs` — Motor de avaliação das regras por processo (`ProcessRules` + `DefaultWhenIdle`); garante prioridade de segurança para qualquer regra ativa `DisableSocd`.
- `src/MainForm.cs` — Interface gráfica minimalista dark-mode (`400 × 470`, DPI-aware, barra de título escura via `dwmapi.dll`) + System Tray integrado (minimizar `_` ou fechar `X` envia direto para a bandeja; clique esquerdo reabre), botão principal de toggle SOCD, lista limpa de regras por processo e menu `Opções ▾`.
- `src/ProcessPickerForm.cs` — Seletor de processos em execução com filtro em tempo real para adicionar jogos/apps sem digitar nomes manualmente.
- `installer/SetupProgram.cs` — Instalador e desinstalador nativo do Windows (`AulaSocdSwitcher-Setup.exe`) com `AulaSocdSwitcher.exe` embutido como recurso; instala em `%LOCALAPPDATA%\Programs\AulaSocdSwitcher`, cria atalhos, configura `HKCU\...\Run` com `--minimized` e registra desinstalador em `HKCU\...\Uninstall\AulaSocdSwitcher`.
- `src/Config.cs` — Serialização JSON usando `System.Web.Script.Serialization.JavaScriptSerializer` (embutido no .NET Framework 4.8), com migração automática de `ProcessNames` (v1.0) para `ProcessRules` (v1.1+).
- `src/Program.cs` — Entry point (`SetProcessDPIAware`), single-instance `Mutex` + `EventWaitHandle` (reabre a janela existente ao clicar novamente no `.exe`), `--minimized` e modo CLI (`--help`, `--list`, `--status`, `--cs2`, `--normal`, `--save-normal`, `--save-cs2`).
- `build.ps1` — Script de build local e CI (com `/codepage:65001` no `csc.exe`). Gera `dist/AulaSocdSwitcher.exe` e `dist/AulaSocdSwitcher-Setup.exe`.
- `.github/workflows/build.yml` — Compila o app e o instalador em `windows-latest`, roda smoke tests `--help`, gera `SHA256SUMS.txt`, sobe artifacts e cria GitHub Release em tags `v*`.

---

## 2. Protocolo HID AULA / SONiX HE (`0xAA` / `0x55`)

### Descoberta de dispositivos
- **Dongle 2.4GHz:** `VID = 0x0C45`, `PID = 0xFEFC` / `0xFEFE` (e variantes `0x0C45`), interface `UsagePage = 0xFF80` (`Usage = 0x0001` ou `0x0071`, `In=33 Out=33`, payload de 32 bytes -> chunks de **24 bytes**) ou `UsagePage = 0xFF68` (`In=65 Out=65`, chunks de **56 bytes**).
- **USB Cabeado:** `VID = 0x0C45` (ex.: `0x80A1` MINI60HE MAX) ou `VID = 0x38A6` (`0x27xx`–`0x29xx`), interface `UsagePage = 0xFF68`, `Usage = 0x0061` (`In=65 Out=65`, payload de 64 bytes -> chunks de **56 bytes**).
- Não exige privilégios de Administrador para abrir `GENERIC_READ | GENERIC_WRITE` nessas interfaces vendor-defined.

### Framing de pacotes
- **Report ID:** `0x00` (byte 0 do buffer passado a `WriteFile`).
- **Cabeçalho de envio (8 bytes após Report ID):**
  `[0xAA, cmd, chunkLen, addr & 0xFF, (addr >> 8) & 0xFF, 0x00, isLast ? 1 : 0, 0x00]` + `data[0..chunkLen-1]`.
- **Resposta esperada (ACK):**
  `inBuf[1] == 0x55 && inBuf[2] == cmd` e `(inBuf[4] | (inBuf[5] << 8)) == addr`. Pacotes assíncronos (como notificação de bateria `0xFA`) devem ser ignorados enquanto aguarda o ACK correspondente.

### Comandos suportados
| Leitura | Escrita | Tamanho | Função |
|---|---|---|---|
| `0x10` | — | 56 B | `GET_DEVICE_INFO` (VID/PID, firmware, modo, bateria %, `currentProfile`, `maxProfile`) |
| `0x11` | `0x21` | 56 B | `GET/SET_GAME_MODE` (Win lock, deadzones, polling rate, sleep, etc.) |
| `0x12` | `0x22` | 512 B | `GET/SET_KEY` (128 slots × 4 bytes; **SOCD** usa `pageType = 0x0B`, `mode`, `key1`, `key2`; padrão é `0x00 0x00 0x00 0x00`) |
| `0x13` | `0x23` | 16 B | `GET/SET_LED_EFFECT` (ao gravar, sempre definir assinaturas `t[4]=0xFF`, `t[14]=0xAA`, `t[15]=0x55`) |
| `0x14` | `0x24` | 512 B | `GET/SET_CUSTOM_LED` (128 slots × 4 bytes: `ledId, R, G, B`; após gravar, reenviar `0x23` para forçar refresh visual imediato) |
| `0x17` | `0x27` | 1024 B | `GET/SET_MAGNETIC_AXIS_RT` (128 teclas × 8 bytes: ponto de atuação e Rapid Trigger) |

> **Importante sobre `SET_PROFILE (0x90)`:** em firmwares com `MaxProfile = 0` (como o MINI60HE MAX v1.53), o comando `0xAA 0x90 <idx>` retorna ACK `0x55 0x90 <idx>`, mas **não** troca perfil interno. A troca real de perfil é feita reenviando os blocos que diferem (`0x22`, `0x23`, `0x24`, etc.).

---

## 3. Regras Críticas de Segurança (Hardware e Anti-Cheat)

1. **Nunca travar o dongle 2.4GHz:**
   - **NÃO** chamar `HidD_FlushQueue` antes das transferências.
   - Sempre chamar `ResetEvent` antes de cada `ReadFile`/`WriteFile` em eventos manual-reset (evita spin-loop de `CancelIoEx` que trava o link RF do dongle).
   - Manter `chunkDelayMs >= 25` entre chunks e pausas de `180–300ms` entre blocos diferentes (`SET_KEY`, `SET_CUSTOM_LED`, etc.).
   - Evitar rajadas consecutivas grandes (ex.: `GET + SET + GET` = 66 pacotes seguidos). Preferir cache local (`keymatrix-backup.bin` / `profiles/*.json`) e envio diferencial.
2. **Nunca enviar comandos destrutivos ou não verificados:**
   - Nunca usar comandos de calibração (`0x64`–`0x6A`), OTA (`0x80`–`0x86`) ou factory reset (`0x0F`).
   - Nunca enviar `SET_KEY (0x22)` parcial com `isLast=1` — sempre enviar os 512 bytes completos preservando todas as demais teclas do usuário.
3. **Compatibilidade com Anti-Cheat (VAC / Vanguard):**
   - **Nunca** adicionar hooks de teclado (`SetWindowsHookEx`, `SendInput`, drivers kernel/Interception) nem ler/injetar memória de processos de jogos.
   - O aplicativo deve permanecer 100% passivo em relação ao jogo: apenas consultar `Process.GetProcessesByName(...)` e enviar pacotes HID oficiais de configuração ao teclado.

---

## 4. Diretrizes de Código, Build e Release

- **Compatibilidade C# 5.0:** enquanto `build.ps1` mantiver fallback para `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, **não usar sintaxe C# 6+** (evitar `$""`, `?.`, `out var`, `nameof`, `??=`, expression-bodied members). Manter zero dependências NuGet para continuar gerando um único `.exe` leve (~42 KB) sem DLLs externas.
- **Testes antes de commitar:**
  ```powershell
  .\build.ps1
  .\dist\AulaSocdSwitcher.exe --help
  .\dist\AulaSocdSwitcher.exe --list
  ```
  Ao testar em hardware real, prefira `--status` (3 chunks somente leitura) antes de qualquer escrita.
- **Privacidade no Git:** nunca commitar arquivos pessoais do usuário (`config.json`, `profiles/`, `keymatrix-backup.bin`, `watcher.log`, `dist/`). Todos estão protegidos no `.gitignore`.
- **Publicação de nova versão:**
  ```powershell
  git tag v1.x.y
  git push origin v1.x.y
  ```
  A GitHub Action gera automaticamente `AulaSocdSwitcher.exe`, `SHA256SUMS.txt` e publica a Release.
