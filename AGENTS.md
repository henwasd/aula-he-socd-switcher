# AGENTS.md — Guia para Agentes (Antigravity)

Este repositório contém o **AULA HE Control** (executável `AulaSocdSwitcher.exe`, ~200 KB, zero dependências externas), um Hub completo em tema moderno **Gruvbox Dark** para teclados magnéticos **AULA / SONiX HE** via protocolo HID oficial (`0xAA`/`0x55`), operando tanto pelo **dongle 2.4GHz** quanto pelo **cabo USB**.

---

## 1. Arquitetura Modular do Projeto (`v2.0.0`)

- `src/AulaSocdSwitcher.csproj` — Projeto SDK-style `net48` (`WinExe`), sem pacotes NuGet externos.
- `src/Program.cs` — Entry point (`SetProcessDPIAware`), `Application.EnableVisualStyles()`, single-instance `Mutex` + `EventWaitHandle`, `--minimized`, CLI (`--help`, `--list`, `--status`, `--cs2`, `--normal`, `--save-normal`) e migração automática `LegacyMigrator`.
- **`src/Domain/`**
  - `KeyboardLayout.cs` — Mapa físico de coordenadas e HID Usage padrão das 61 teclas do **AULA MINI60HE MAX**.
  - `HardwareModels.cs` — DTOs e codecs validados: `DeviceInfo`, `NativeLedModeInfo` (modos `1..19`), `LedLayerConfig`, `GameModeSettings` (`0x11`/`0x21`, 56 B), `MagneticRtTable` (`0x17`/`0x27`, 1024 B), `HidKeyCatalog`, `SocdModeInfo` (`1..4`) e `KeyMatrixTable` (`0x12`/`0x22` e `0x16`/`0x26`, 512 B).
  - `KeyboardProfile.cs` — Schema de perfil (`profiles/<id>.json`).
  - `AutomationConfig.cs` — Configuração principal (`config.json`, regras por processo, indicador SOCD) e `JsonFormatter`.
  - `LegacyMigrator.cs` — Migração não-destrutiva da v1.x (`normal.json`/`cs2.json` -> `_legacy_backup/`, `padrao.json`, `sem-socd.json` + detecção automática do indicador visual de SOCD).
- **`src/Hardware/`**
  - `HidTransport.cs` — P/Invoke nativo (`setupapi.dll`, `hid.dll`, `kernel32.dll`), descoberta automática de interfaces vendor e framing `0xAA`/`0x55` em I/O overlapped com timeout e chunk delay seguro.
  - `DeviceCommandQueue.cs` — Fila serializada para nunca colidir comandos HID entre threads (UI, automação, CLI).
  - `AulaProtocol.cs` — Leitura/escrita de blocos (`GetDeviceInfo`, `ReadFullProfileBlocks`, `Read/WriteGameMode`, `Read/WriteMagneticRt`, `Read/WriteKeyMatrix`, `Read/WriteFnMatrix`, `WriteLedConfig`).
  - `LiveLedStreamer.cs` — Engine de efeitos em camada dupla e streaming RAM ~25 FPS **estritamente em USB cabeado** (`0x32` / limpeza `0x36`).
- **`src/Services/`**
  - `ProfileService.cs` — CRUD de perfis, aplicação diferencial (envia apenas blocos modificados), composição do indicador visual de SOCD sobre os LEDs e remoção garantida de bytes `0x0B` quando SOCD está OFF.
  - `AutomationService.cs` — Avaliador de processos em execução com prioridade estrita anti-VAC (`DisableSocd` sempre vence `EnableSocd`).
  - `StartupService.cs` / `LogService.cs` — Registro em `HKCU\...\Run` e log rotacionado `watcher.log`.
- **`src/UI/`**
  - `Controls/GruvboxControls.cs` (`GruvboxTheme`, `GruvboxCard`, `GruvboxButton`, `GruvboxNavButton`, `GruvboxSegment`, `GruvboxSlider`) e `Controls/KeyboardViewControl.cs` (`LedPreview`, `SlotSelection`, `ActuationMap`, `KeyMap`).
  - `Tabs/OverviewTab.cs`, `Tabs/LightingTab.cs`, `Tabs/ActuationTab.cs`, `Tabs/KeysSocdTab.cs`, `Tabs/PerformanceTab.cs`.
  - `MainForm.cs` & `ProcessPickerForm.cs` — Hub Gruvbox Dark (`936×588`) com sidebar lateral, barra de título escura e integração completa com System Tray.
- `installer/SetupProgram.cs` — Instalador/desinstalador Gruvbox Dark (`AulaSocdSwitcher-Setup.exe`) com upgrade transparente em `%LOCALAPPDATA%\Programs\AulaSocdSwitcher`.
- `build.ps1` & `.github/workflows/build.yml` — Build via `dotnet` ou fallback `csc.exe /codepage:65001` e CI/CD de Releases.

---

## 2. Protocolo HID AULA / SONiX HE (`0xAA` / `0x55`)

### Descoberta de dispositivos
- **Dongle 2.4GHz:** `VID = 0x0C45`, `PID = 0xFEFC` / `0xFEFE` (e variantes `0x0C45`), interface `UsagePage = 0xFF80` (`Usage = 0x0001` ou `0x0071`, `In=33 Out=33`, payload de 32 B -> chunks de **24 B**, `ChunkDelayMs >= 25`) ou `UsagePage = 0xFF68`. **Não suporta streaming RGB live (`0x30`/`0x35`) no fw 1.53.**
- **USB Cabeado:** `VID = 0x0C45` (ex.: `0x80A1` MINI60HE MAX) ou `VID = 0x38A6` (`0x27xx`–`0x29xx`), interface `UsagePage = 0xFF68`, `Usage = 0x0061` (`In=65 Out=65`, chunks de **56 B**). Suporta streaming live `0x32` (5 pacotes de 56 B).
- Não exige privilégios de Administrador para abrir `GENERIC_READ | GENERIC_WRITE` nessas interfaces vendor-defined.

### Framing de pacotes
- **Report ID:** `0x00` (byte 0 do buffer passado a `WriteFile`).
- **Cabeçalho de envio (8 bytes após Report ID):**
  `[0xAA, cmd, chunkLen, addr & 0xFF, (addr >> 8) & 0xFF, 0x00, isLast ? 1 : 0, 0x00]` + `data[0..chunkLen-1]`.
- **Resposta esperada (ACK):**
  `inBuf[1] == 0x55 && inBuf[2] == cmd` e `(inBuf[4] | (inBuf[5] << 8)) == addr`. Pacotes assíncronos (como bateria `0xFA`) devem ser ignorados enquanto aguarda o ACK.

### Comandos suportados e verificados
| Leitura | Escrita | Tamanho | Função e Detalhes |
|---|---|---|---|
| `0x10` | — | 56 B | `GET_DEVICE_INFO` (VID/PID, firmware, modo, bateria %) |
| `0x11` | `0x21` | 56 B | `GET/SET_GAME_MODE`: `b[1]` locks (`1`=Win, `2`=AltTab, `4`=AltF4), `b[3]` sleep (`0..30`), `b[5]` polling (`0..6`), `b[6]` OS, `b[8..9]` deadzones, `b[11]` stability, `b[14]` autoCalib, `b[17]` NKRO; sempre clonar os 56 B (preserva `b[15]=0x01`). |
| `0x12` | `0x22` | 512 B | `GET/SET_KEY` (128 slots × 4 B): `00`=Default, `01`=Mouse, `02`=Tecla (`b[2]=HID`, `0`=Desativada), `03`=Mídia, `0B <modo> <hid1> <hid2>`=SOCD (`1`=Key1, `2`=Key2, `3`=Última tecla, `4`=Neutro). |
| `0x13` | `0x23` | 16 B | `GET/SET_LED_EFFECT` (`b[0]=1..19` nativo ou `20` custom; sempre gravar assinaturas `t[4]=0xFF`, `t[14]=0xAA`, `t[15]=0x55`). |
| `0x14` | `0x24` | 512 B | `GET/SET_CUSTOM_LED` (128 slots × 4 B: `ledId, R, G, B`). Aguardar **`300ms`** antes de enviar `0x23` no dongle! |
| `0x16` | `0x26` | 512 B | `GET/SET_FN_KEY` (128 slots × 4 B, mesma codificação de `0x12`/`0x22`; preservar slots `0x0D` de sistema/LED). |
| `0x17` | `0x27` | 1024 B | `GET/SET_MAGNETIC_AXIS_RT` (128 × 8 B, unidade `0.01 mm`): `o+0` AxisType (preservar valor não-zero), `o+1` flags (`1`=ContinuousRT, `2`=Rampage), `o+2..3` trigger, `o+4..5` pressRT (`0`=OFF), `o+6..7` releaseRT. |
| — | `0x32`/`0x36` | — | Streaming RAM USB (somente cabo USB; `0x36` limpa o frame live). |

---

## 3. Regras Críticas de Segurança (Hardware e Anti-Cheat)

1. **Nunca travar o dongle 2.4GHz:**
   - **NÃO** chamar `HidD_FlushQueue` antes das transferências.
   - Sempre chamar `ResetEvent` antes de cada `ReadFile`/`WriteFile` em eventos manual-reset.
   - Manter `chunkDelayMs >= 25` entre chunks, pausas de `180–300ms` entre blocos diferentes e **obrigatório `300ms`** após `SET_CUSTOM_LED (0x24)` antes de `SET_LED_EFFECT (0x23)`.
   - **Nunca** iniciar streaming (`0x30`/`0x32`/`0x35`) quando `OutputReportLength < 65` (dongle 2.4GHz).
2. **Preservar dados originais e nunca enviar comandos destrutivos:**
   - Nunca usar comandos de calibração (`0x64`–`0x6A`), OTA (`0x80`–`0x86`) ou factory reset (`0x0F`).
   - Nunca zerar bytes não editados ao gravar `0x21`, `0x22`, `0x26` ou `0x27` — sempre clonar o bloco lido do teclado e alterar apenas os campos/slots selecionados.
3. **Compatibilidade com Anti-Cheat (VAC / Vanguard):**
   - **Nunca** adicionar hooks de teclado (`SetWindowsHookEx`, `SendInput`, drivers kernel/Interception) nem ler/injetar memória de processos de jogos.
   - Quando SOCD está desligado, remover **todos** os bytes `0x0B` da matriz enviada ao teclado.

---

## 4. Diretrizes de Código, Build e Teste Local

- **Compatibilidade C# 5.0:** `build.ps1` usa `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe` localmente. **NÃO usar sintaxe C# 6+** (evitar `$""`, `?.`, `out var`, `nameof`, `??=`, expression-bodied members).
- **Testar localmente antes de commitar ou publicar tag:** nunca executar `git commit`, `git push` ou criar tag antes de testar no hardware real e receber aprovação do usuário.
- **Não deixar GUI rodando no shell do agente:** iniciar o `.exe` GUI direto no `run_command` prende o mutex de instância única invisível ao desktop do usuário. Use apenas comandos CLI (`--help`, `--list`, `--status`) para verificação automatizada.
- **Privacidade no Git:** nunca commitar `config.json`, `profiles/`, `watcher.log` ou `dist/`.
