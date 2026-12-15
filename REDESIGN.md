# vmPing – redizajn používateľského rozhrania

Tento dokument popisuje všetky zmeny, ktoré vznikli pri redizajne vmPing. Úpravy vychádzajú z hlavnej vetvy repozitára [r-smith/vmPing](https://github.com/r-smith/vmPing) (commit `0287d0f`, november 2026), teda z kódu novšieho ako vydanie v1.4.1, ktorý už obsahuje systém svetlej a tmavej témy. Všetky zmeny sú vo vetve `redesign`.

Cieľom bolo prejsť od plnofarebných plôch na moderný vzhľad s kartami. Každý host má neutrálnu kartu, stav ukazuje farebný štítok, latencia je zobrazená veľkým číslom a grafom a celé okno má jednotný štýl ikon a tlačidiel v svetlej aj tmavej téme.

## Prehľad zmenených súborov

| Súbor | Druh zmeny |
|---|---|
| `Themes/Colors.Light.xaml` | nové farby svetlej témy, nový kľúč `Theme.Probe.Down.Background` |
| `Themes/Colors.Dark.xaml` | nové farby tmavej témy, nový kľúč `Theme.Probe.Down.Background` |
| `Themes/ValueConverters.xaml` | registrácia prevodníka `SizeAtLeastToVisibilityConverter` |
| `Views/MainWindow.xaml` | nová karta hosta, horná lišta, súhrnný pruh, filter, karta „Add a host“ |
| `Views/MainWindow.xaml.cs` | súhrnný pruh, filter hostov, prepínač témy, okraje a zaoblenia kariet |
| `Views/IsolatedPingWindow.xaml` | samostatné okno prerobené na kartu v novom štýle |
| `Probes/PingStatistics.cs` | posledná latencia, texty pre kartu, história pre graf |
| `Controls/Sparkline.cs` | **nový súbor**: ovládací prvok s grafom latencie |
| `Converters/ValueConverters.cs` | nový prevodník `SizeAtLeastToVisibilityConverter` |
| `Configuration/ProbeColors.cs` | nové predvolené farby stavov, staré predvolené farby verzie 1.4.1 |
| `Configuration/ConfigFile.cs` | rozpoznanie starých predvolených farieb pri prevode konfigurácie |
| `Configuration/ApplicationOptions.cs` | predvolená veľkosť okna 600 × 580 |
| `vmPing.csproj` | pridaný súbor `Controls/Sparkline.cs` |

Spolu 13 súborov, z toho jeden nový.

## Zmeny podľa krokov

### Krok 1: Farby tém

V súboroch `Colors.Light.xaml` a `Colors.Dark.xaml` sa zmenili iba hodnoty farieb, názvy kľúčov ostali rovnaké.

- **Svetlá téma:** sivé pozadie okna (`#f4f5f7`), biele panely, jemné okraje (`#e3e6ea`), text `#111827`.
- **Tmavá téma:** tmavomodro-sivé tóny (`#0e1014`, `#171a20`, okraje `#262a33`), text `#e6e8ec`.
- **Akcentová modrá** `#2563eb` pre hlavné tlačidlá, výber a fokus (v tmavej téme `#60a5fa` pre akcent a fokus).
- **Farby štítkov stavu** (Up, Down, High latency) zladené s návrhom.

### Krok 2a: Karta hosta a štítok stavu

- **Neutrálne pozadie:** karta hosta už nie je zafarbená podľa stavu, má farbu panelu témy.
- **Zaoblenia a medzery:** zaoblené rohy 10 px a väčšie medzery medzi kartami. Platí, keď je zapnutá voľba *Space between probes*.
- **Štítok stavu** v hlavičke karty: *Online*, *Offline*, *High latency*, *Unstable* alebo *Error*, s bodkou vo farbe stavu z nastavení.
- **Výpadok:** karta, ktorá je offline, má jemne ružové pozadie a okraj vo farbe stavu *Down*.
- **Text výpisu** používa farby textu témy namiesto farieb navrhnutých pre farebné pozadie.
- **Predvolené farby stavov** v `ProbeColors.cs` podľa návrhu:

| Stav | Svetlá téma | Tmavá téma |
|---|---|---|
| Up | `#10b981` | `#34d399` |
| Down | `#dc2626` | `#f87171` |
| Indeterminate (Warning) | `#d97706` | `#fbbf24` |
| Error | `#b45309` | `#f59e0b` |

**Oprava prevodu konfigurácie:** staršie verzie vmPing ukladali farby sond do súboru `vmPing.xml`. Nová verzia pri štarte vytvorí zo zmenených farieb vlastnú tému „My colors“. Keďže sa zmenili predvolené farby, staré predvolené farby by sa omylom považovali za vlastné. `ProbeColors.CreateLegacyLightDefaults()` preto obsahuje predvolené farby verzie 1.4.1 a `ConfigFile.UpgradeColors()` ich rozpozná ako nezmenené.

### Krok 2b: Číslo latencie a štatistiky

- **Veľké číslo** s časom poslednej odpovede v ms (pri veľmi rýchlych odpovediach „<1“). Pri strate paketu sa zobrazí *Timeout* červenou, pri vysokej latencii jantárové číslo.
- **Strata a priemer** vpravo, napríklad *Loss 0 %* a *Avg 3 ms*.
- **Počty Sent / Received / Lost** sú v bublinke po prejdení myšou namiesto tmavého pruhu pod výpisom.

`PingStatistics.cs` dostal nové vlastnosti `LastTime`, `LatencyText`, `LatencyUnit`, `LossText` a `AverageText`. Existujúca logika počítania sa nezmenila.

### Krok 2c a 7: Graf latencie

- **Nový ovládací prvok** `Controls/Sparkline.cs` kreslí posledných 30 pingov ako čiaru s jemnou výplňou a stratené pakety ako značky pri spodnom okraji.
- **História:** `PingStatistics` si pamätá posledných 30 meraní (`GetHistory()`, `HistoryVersion`) a pri novom spustení ju vynuluje.
- **Farba čiary** podľa stavu (zelená, jantárová), pri výpadku sivá, aby vynikli červené značky.
- **Graf je za výpisom pingov** a výpis tak má celú výšku karty.
- **Graf ustupuje textu:** zmeria pravý okraj najdlhšieho viditeľného riadku výpisu. Pod textom je graf len slabo naznačený a za koncom textu sa na šírke 48 px plynulo zosilní. Prekresľuje sa pri novom pingu, zmene textu aj posúvaní výpisu.

### Krok 3: Súhrnný pruh

- **Pruh pod hornou lištou** ukazuje počty hostí *online*, *high latency* a *offline*.
- **Vpravo** je stav a nastavenia, napríklad *Running · interval 1 s · timeout 2 s*. Keď nepinguje žiadny host, zobrazí sa *Stopped*.
- **Počítajú sa** len bežiaci hostia, nie komentáre ani zastavené karty.
- **Obnovovanie:** raz za sekundu a pri pridaní alebo odobratí hosta.

### Krok 4 a 5: Horná lišta

- **Tlačidlá ako na návrhu:** *Add host*, *Columns: N* (s aktuálnym počtom stĺpcov) a *Favorites* majú podklad a rámik.
- ***Favorites*** sa presunuli z hlavného menu priamo do lišty.
- ***Start all / Stop all*** je plné modré tlačidlo, oddelené zvislou čiarou.
- **Vpravo** je prepínač svetlej a tmavej témy a hlavné menu s ikonou posuvníkov (namiesto pôvodnej šípky).
- **Ikony** *Add host*, *Columns*, *Favorites*, témy a menu sú nakreslené jednotným tenkým štýlom.
- **Filter hosts:** pri písaní sa zobrazia len hostia, ktorých adresa alebo alias obsahuje zadaný text. Prázdne karty ostávajú viditeľné vždy. Pole sa skryje, keď je okno užšie ako 900 px. Je umiestnené mimo menu, aby písanie nespúšťalo klávesové skratky menu.

### Krok 4 a 5: Karta „Add a host“

- **Nová karta**, ktorá ešte nepingovala, má prerušovaný obrys, ikonu plusu a nápis *Add a host* s podnadpisom *Hostname, IP address or host:port*.
- **Prispôsobenie výške:** v nízkej karte sa najprv skryje ikona, potom podnadpis a nakoniec nadpis. Pole na adresu ostáva vždy viditeľné.
- **Karta sa nemení počas písania**, na bežnú kartu sa zmení až po spustení.

### Krok 6: Jednotný vzhľad karty a samostatné okno

- **Ikony v hlavičke karty** (úprava aliasu, samostatné okno, zatvorenie) sú nakreslené rovnakým štýlom ako ikony v lište.
- **Spodný riadok karty** je vo všetkých stavoch rovnaký: pole s adresou je samostatný zaoblený rámček a tlačidlo stojí vedľa neho.
- **Tlačidlo** je plné modré, keď by sondu spustilo (*Ping*, *Look up*, *Trace*), a obrysové počas behu (*Stop*).
- **Samostatné okno** (`IsolatedPingWindow.xaml`) je jedna veľká karta v novom štýle: hlavička s názvom, typom sondy a štítkom stavu, veľké číslo latencie so stratou a priemerom a výpis s grafom v pozadí.

### Ostatné úpravy

- **Okraj karty pri výpadku** má vlastný svetlejší odtieň (`Theme.Probe.Down.Background`: `#fff5f5` vo svetlej, `#1e1214` v tmavej téme), aby štítok *Offline* vynikol.
- **Predvolená veľkosť okna** je 600 × 580 namiesto 800 × 400. Uplatní sa pri novej inštalácii. Pri existujúcej konfigurácii treba veľkosť nastaviť v *Options → Startup → Window size*.
- **Uložená veľkosť okna** sa použije len pri voľbe *Remember* alebo *Fixed*. Pri inej hodnote ostáva predvolená veľkosť z `MainWindow.xaml`.
- **Odoslanie Enterom:** presun fokusu na ďalšiu kartu hľadá kartu podľa objektu, nie podľa indexu, aby fungoval aj so zapnutým filtrom.

## Nové prvky v kóde

| Prvok | Kde | Účel |
|---|---|---|
| `Sparkline` | `Controls/Sparkline.cs` | graf latencie s ustupovaním textu (`Statistics`, `Stroke`, `LossBrush`, `TextSource`) |
| `SizeAtLeastToVisibilityConverter` | `Converters/ValueConverters.cs` | skryje prvok, keď je výška menšia ako parameter |
| `Theme.Probe.Down.Background` | `Themes/Colors.*.xaml` | pozadie karty pri výpadku |
| `ToolbarButton`, `ToolbarIconButton`, `ToolbarSeparator`, `PrimaryMenuItemTemplate` | `Views/MainWindow.xaml` | štýly hornej lišty |
| `RefreshSummary()`, `FilterText_TextChanged()`, `ThemeToggle_Click()` | `Views/MainWindow.xaml.cs` | súhrnný pruh, filter, prepínač témy |
| `CreateLegacyLightDefaults()` | `Configuration/ProbeColors.cs` | predvolené farby verzie 1.4.1 |

## Známe obmedzenia

- **Nové texty sú len po anglicky:** *Online*, *Offline*, *High latency*, *Unstable*, *Add a host*, *Filter hosts*, *Running*, *Stopped* a ďalšie sú zatiaľ priamo v kóde. Treba ich presunúť do súboru s reťazcami (`Properties/Strings.resx`), aby fungovali preklady.
- **Vlastné farby textu a štatistík** z nastavení sa už nepoužívajú, lebo boli navrhnuté na farebné pozadie karty. Farby pozadia sond sa naďalej používajú pre bodku v štítku, okraj karty pri výpadku a čiaru grafu.
- **Modré tlačidlo *Ping*** na karte nemení farbu pri prejdení myšou.
- **Prepínač témy** mení tému pre aktuálne spustenie. Natrvalo sa uloží až s ostatnými nastaveniami (*Keep these settings next time vmPing starts*).
- **Rozloženie lišty:** okraj poľa *Filter hosts* je nastavený pevne podľa šírky dvoch tlačidiel vpravo.
- **Nový vzhľad karty** je navrhnutý pre zapnutú voľbu *Space between probes*. Bez nej sa karty zlepia do mriežky bez zaoblení.

## Kompilácia

1. Otvoriť `vmPing.sln` vo Visual Studiu 2022 s workloadom *.NET desktop development* (.NET Framework 4.7.2).
2. Zvoliť konfiguráciu **Release** a dať **Build → Rebuild Solution**.
3. Výsledný súbor je v `vmPing\bin\Release\vmPing.exe`.
