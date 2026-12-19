<div align="center">

<img src="src/ProjectsManagement.Desktop/Assets/app.ico" width="72" alt="Ikona Projects Management" />

# Projects Management

**Jedno okno na lokalne projekty, zajmowane przez nie porty i otwierane przez nie okna.**

![Platforma](https://img.shields.io/badge/platforma-Windows%2010%20%7C%2011-0078D4)
![.NET](https://img.shields.io/badge/.NET-10-512BD4)
![UI](https://img.shields.io/badge/UI-WPF%20%2B%20Fluent-5C2D91)
![Licencja](https://img.shields.io/badge/licencja-MIT-green)

[English](README.md) · **Polski**

</div>

![Przegląd](docs/screenshots/overview-pl.png)

## Po co

Gdy pracujesz nad wieloma projektami, każdy dzień zaczyna się tak samo: znaleźć folder, otworzyć w nim
terminal, znowu wpisać `npm run dev`, a potem odkryć, że port 3000 wciąż trzyma wczorajszy serwer.
Projects Management ma to wszystko pod jednym kliknięciem.

## Funkcje

**Przegląd**
- Strona startowa co minutę sprawdza komputer: pierścień pokazuje działające projekty, ostrzeżenia
  i problemy, a kafelek w menu, ile rzeczy jest do uporządkowania
- Znajduje serwery zostawione na portach deweloperskich (3000, 5173, 8080, ...) poza Twoimi projektami,
  port projektu zajęty przez inny program, nieistniejące foldery projektów i karty terminala bezczynne od godzin
- Każde znalezisko naprawisz jednym kliknięciem (zabij proces, zwolnij port, wskaż folder, zatrzymaj terminal)
  albo uporządkujesz wszystko naraz po potwierdzeniu; brakujące foldery zawsze czekają na Twoją decyzję
- „Działa teraz” pokazuje projekty nasłuchujące na porcie, z przyciskiem Zatrzymaj
- Ostrzega, gdy jeden program zajmuje dużą część RAM-u, z przyciskiem zwalniającym jego pamięć

**Projekty**
- Lista folderów projektów: dodaj pojedynczy folder albo przeskanuj folder z kodem i dodaj wszystko, co znajdzie
  (rozpoznaje `.git`, `package.json`, `*.sln`, `pyproject.toml`, `Cargo.toml`, `go.mod` i inne)
- Wyszukiwanie po nazwie, folderze lub tagu, ulubione, notatki
- Otwieranie projektu w Eksploratorze, VS Code, Wierszu polecenia, Windows PowerShell, PowerShell 7, Git Bash lub Windows Terminal
- Zapisane komendy, których często używasz (`npm run dev`, `dotnet watch`, ...), każda z własną powłoką i folderem roboczym;
  komenda może mieć kilka linii i wtedy działa jak skrypt (.cmd, .ps1 lub .sh, zależnie od powłoki)
- Wbudowany terminal: powłoki i zapisane komendy działają w kartach na dole okna (PowerShell, cmd, Git Bash),
  z kolorami, linkami i kopiowaniem; Zatrzymaj kończy komendę i wszystko, co uruchomiła. Albo otwórz je w osobnym oknie
- Każdy projekt ma krótki kod i kolor (`SHP`, `API`), widoczne wszędzie, gdzie się pojawia
- Opcjonalny port serwera deweloperskiego projektu, żeby Przegląd wiedział, gdy zajmie go coś innego
- Opcjonalny limit pamięci i CPU projektu dla jego kart terminala, żeby build czy serwer nie zajął całego komputera
- Od razu widać, które projekty działają i na jakich portach
- Logo głównych technologii każdego projektu (React, Django, .NET, ...), rozpoznanych z jego plików
- Zaznaczenie kilku projektów (Ctrl/Shift+klik) i usunięcie ich z listy za jednym razem

**Porty**
- Każde gniazdo TCP/UDP z procesem, który je trzyma, czyli `netstat -ano`, tylko czytelnie
- Przy każdym porcie widać projekt, do którego należy (proces lub jego rodzic działa z folderu projektu);
  porty Twoich projektów są na górze listy
- Filtrowanie po porcie, PID, procesie lub projekcie, opcjonalne auto-odświeżanie
- Zabicie procesu, żeby zwolnić port, albo otwarcie `http://localhost:<port>` w przeglądarce

**Okna**
- Wszystkie otwarte okna aplikacji wraz z procesem i projektem
- Pokazanie na wierzchu, minimalizacja, grzeczne zamknięcie (program może zapytać o zapis) albo zabicie
- Nazywanie okien, żeby je odróżnić (np. kilka okien Chrome): nazwa jednego okna albo reguła
  (program + tekst w tytule), która nazwie pasujące okna także po ponownym uruchomieniu programu
- Pulpity wirtualne (Win+Tab): na którym pulpicie jest okno, filtr po pulpicie, przeniesienie okna na inny pulpit albo przejście na jego pulpit

**Zasoby**
- Programy z zużyciem RAM-u i CPU, wszystkie procesy programu razem (Chrome to jedna pozycja)
- Decydujesz, kto pierwszy dostaje RAM i procesor: priorytet, tryb wydajności, priorytet pamięci (komu Windows
  zabiera RAM najpierw, gdy go brakuje), karta graficzna; zwolnienie pamięci programu jednym kliknięciem
- Reguły nakładają te ustawienia na program przy każdym jego starcie (Windows zapomina je po zamknięciu)

**Sesje**
- Kto jest zalogowany, przy konsoli lub przez Pulpit zdalny: stan, komputer klienta, czas logowania i bezczynności
- Procesy każdej sesji z użytkownikiem, pamięcią i projektem; zabijanie procesu
- Wiadomość do sesji, rozłączenie lub wylogowanie użytkownika (inni użytkownicy wymagają uprawnień administratora)

**Inne komputery**
- Sterowanie innym komputerem z Projects Management: jego porty, procesy, okna i pulpity wirtualne,
  na tych samych stronach (komputer wybierasz w przełączniku nad menu)
- Sam znajduje inne komputery w sieci lokalnej; można też wpisać nazwę lub adres
- Parowanie jednorazowym 6-cyfrowym kodem; dostęp sparowanych urządzeń można w każdej chwili odebrać
- Otwieranie projektów drugiego komputera i uruchamianie ich zapisanych komend; okna otwierają się na tamtym ekranie
- Może działać w zasobniku systemowym i startować z Windows, żeby drugi komputer był zawsze osiągalny
- Serwery bez instalowania czegokolwiek: porty, procesy i sesje Pulpitu zdalnego przez WinRM lub DCOM (WMI),
  z kontem domenowym albo zapisanym loginem
- Ruch idzie po HTTPS; każda strona pamięta certyfikat / token drugiej (zobacz [Bezpieczeństwo](#bezpieczeństwo))

**Poza tym**
- Interfejs po polsku i po angielsku; motyw ciemny, jasny albo jak w Windows
- Instalator i automatyczne aktualizacje
- Lokalna baza SQLite na każdym komputerze, eksport/import JSON do przenoszenia listy między komputerami
- Działa bez uprawnień administratora; jednym kliknięciem uruchomisz go ponownie jako administrator,
  gdy trzeba zabić proces systemowy

<table>
  <tr>
    <td><img src="docs/screenshots/projects-pl.png" alt="Projekty" /></td>
    <td><img src="docs/screenshots/ports-pl.png" alt="Porty" /></td>
  </tr>
  <tr>
    <td align="center">Projekty z komendami</td>
    <td align="center">Porty, każdy ze swoim projektem</td>
  </tr>
  <tr>
    <td><img src="docs/screenshots/windows-pl.png" alt="Otwarte okna" /></td>
    <td><img src="docs/screenshots/overview-light.png" alt="Motyw jasny" /></td>
  </tr>
  <tr>
    <td align="center">Otwarte okna z Twoimi nazwami</td>
    <td align="center">Motyw jasny</td>
  </tr>
  <tr>
    <td colspan="2"><img src="docs/screenshots/projects-light.png" alt="Projekty, motyw jasny" /></td>
  </tr>
  <tr>
    <td colspan="2" align="center">Motyw jasny</td>
  </tr>
</table>

## Instalacja

1. Pobierz `ProjectsManagement-win-Setup.exe` z [najnowszego wydania](../../releases/latest).
2. Uruchom. Aplikacja instaluje się dla bieżącego użytkownika, więc nie wymaga uprawnień administratora,
   a .NET ma w zestawie, więc nic więcej nie trzeba instalować.

Nowe wersje pobierają się w tle; pojawia się pasek z przyciskiem *Aktualizuj i uruchom ponownie*.

## Stack technologiczny

| Obszar | Technologia |
|---|---|
| Środowisko | [.NET 10](https://dotnet.microsoft.com/), C# 14 |
| Interfejs | WPF z kontrolkami [WPF-UI](https://github.com/lepoco/wpfui) we własnym wyglądzie inspirowanym CCleanerem: zielony akcent, motyw ciemny/jasny |
| Wbudowany terminal | Pseudokonsola Windows (ConPTY) i obiekty zadań (job objects); [xterm.js](https://xtermjs.org) (MIT) w [WebView2](https://developer.microsoft.com/microsoft-edge/webview2/) |
| Logo technologii | [Simple Icons](https://simpleicons.org) (CC0); logotypy są znakami towarowymi ich właścicieli |
| Czcionki | [Overpass](https://overpassfont.org/) i [Martian Mono](https://github.com/evilmartians/mono), obie na licencji SIL Open Font License, dołączone do aplikacji |
| MVVM | [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/) (właściwości i komendy generowane w czasie kompilacji) |
| Wstrzykiwanie zależności | Microsoft.Extensions.DependencyInjection |
| Baza danych | SQLite przez [Entity Framework Core](https://learn.microsoft.com/ef/core/), z migracjami |
| Integracja z Windows | Win32 P/Invoke (`LibraryImport`): IP Helper API dla portów, `EnumWindows` i spółka dla okien |
| Pulpity wirtualne | [Slions.VirtualDesktop](https://github.com/Slion/VirtualDesktop) (dopasowuje się do nieudokumentowanego API każdej wersji Windows) |
| Zdalne sterowanie | ASP.NET Core minimal API na Kestrelu, wbudowane w aplikację; samopodpisany certyfikat HTTPS, DPAPI dla zapisanych sekretów |
| Tłumaczenia | Pliki `.resx` + [ResxSourceGenerator](https://github.com/dotnet/roslyn-analyzers) generujący klasę `Strings` |
| Instalator i aktualizacje | [Velopack](https://velopack.io), wydania na GitHub Releases |
| Testy | xUnit |
| CI/CD | GitHub Actions: build i testy przy każdym pushu; tag `v*` buduje instalator i publikuje wydanie |

## Budowanie ze źródeł

Wymagania: Windows 10/11 i [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Kstyk/projects-management.git
cd projects-management
dotnet build
dotnet test
dotnet run --project src/ProjectsManagement.Desktop
```

Podczas pracy nad kodem użyj osobnej bazy, żeby nie ruszać swojej prawdziwej listy projektów:

```powershell
$env:PROJECTS_MANAGEMENT_DATA = "$env:TEMP\pm-dev-data"
dotnet run --project src/ProjectsManagement.Desktop
```

Instalator lokalnie (wynik w `artifacts/releases`):

```powershell
./build/Publish-Release.ps1 -Version 0.2.0
```

## Bezpieczeństwo

Zdalne sterowanie pozwala innemu urządzeniu zabijać procesy na Twoim komputerze, więc domyślnie jest bezpieczne:

- **Domyślnie wyłączone.** Włączasz je w *Komputery → Zdalne sterowanie tym komputerem*. Działa, dopóki działa aplikacja
  (otwarte okno albo zasobnik systemowy przy *Ustawienia → Praca w tle*).
- **Tylko zapisane akcje.** Zdalne urządzenie może otworzyć projekt lub uruchomić komendę zapisaną już na tym
  komputerze, wskazaną po identyfikatorze. Nigdy nie wyśle własnej ścieżki ani komendy do wykonania.
- **Parowanie.** Urządzenie dostaje dostęp tylko z 6-cyfrowym kodem pokazanym na tym komputerze. Kod jest ważny
  2 minuty, działa raz i przepada po 5 błędnych próbach.
- **Tokeny.** Sparowane urządzenie dostaje losowy 256-bitowy token. Agent przechowuje tylko jego skrót SHA-256,
  a klient trzyma go zaszyfrowanego dla bieżącego użytkownika Windows (DPAPI). Dostęp możesz odebrać w każdej chwili.
- **HTTPS z przypiętym certyfikatem.** Agent używa samopodpisanego certyfikatu. Klient zapamiętuje jego odcisk
  przy parowaniu („zaufanie przy pierwszym użyciu”) i później odrzuca każdy inny certyfikat,
  więc **paruj w sieci, której ufasz**.
- **Loginy serwerów.** Dla serwerów spoza domeny nazwa użytkownika i hasło są przechowywane zaszyfrowane dla Twojego
  konta Windows (DPAPI). Najlepiej użyj osobnego konta tylko z potrzebnymi uprawnieniami.
- **Sieć.** Używaj w sieci domowej lub firmowej albo przez VPN, np. Tailscale. Przycisk zapory otwiera port
  tylko dla sieci *prywatnych*. Nigdy nie przekierowuj portu do internetu.
- **Wykrywanie.** Gdy zdalne sterowanie jest włączone, aplikacja odpowiada na rozgłoszenia „kto tu jest?” na porcie UDP 47801
  nazwą komputera i portem HTTPS, niczym więcej. Rozgłoszenia nie wychodzą poza sieć lokalną.

Znalazłeś problem z bezpieczeństwem? Zgłoś go jako prywatne
[security advisory](https://github.com/Kstyk/projects-management/security/advisories/new), a nie publiczne zgłoszenie.

## Wydawanie nowej wersji

1. Upewnij się, że `AppInfo.RepositoryUrl` w `src/ProjectsManagement.Desktop/AppInfo.cs` wskazuje na to repozytorium;
   tam zainstalowane kopie szukają aktualizacji.
2. Wypchnij tag z wersją:

   ```powershell
   git tag v0.2.0
   git push origin v0.2.0
   ```

[Workflow wydania](.github/workflows/release.yml) uruchamia testy, buduje instalator i publikuje GitHub Release,
a zainstalowane kopie same się aktualizują.

## Struktura projektu

```
src/
  ProjectsManagement.Core      Integracja z Windows: porty, okna, procesy, powłoki. Bez UI i bez bazy.
  ProjectsManagement.Data      Baza SQLite (EF Core), ustawienia, eksport/import JSON.
  ProjectsManagement.Remote    Agent (API HTTPS) i klient do innych komputerów.
  ProjectsManagement.Desktop   Aplikacja WPF: widoki, view modele, tłumaczenia, aktualizacje.
tests/
  ProjectsManagement.Core.Tests
build/
  Publish-Release.ps1          Buduje instalator i paczki aktualizacji.
docs/
  ROADMAP.md, screenshots/
```

Zasady, które warto znać przed zmianami:

- **Core i Data zwracają dane, nie zdania.** `ProcessKiller.Kill` zwraca `KillResult`;
  dopiero projekt Desktop zamienia go na tekst w języku użytkownika (`Localization/Describe.cs`).
- **Wszystkie deklaracje Win32 są w jednym pliku**: `Core/Interop/NativeMethods.cs`.
- **View modele nie otwierają okien same**; robią to przez `DialogService`.
- **Zmiany schematu bazy to migracje EF Core**, stosowane automatycznie przy starcie:

  ```powershell
  dotnet ef migrations add <Nazwa> --project src/ProjectsManagement.Data --startup-project src/ProjectsManagement.Desktop -o Migrations
  ```

## Dodanie języka

1. Skopiuj `src/ProjectsManagement.Desktop/Localization/Strings.pl.resx` jako `Strings.<kultura>.resx` i przetłumacz wartości.
2. Dodaj język do `Languages.All` w `Localization/Languages.cs`.
3. Dodaj kulturę do `SatelliteResourceLanguages` w `Directory.Build.props`.

`LocalizationTests` nie przejdzie, jeśli w tłumaczeniu brakuje tekstu albo różnią się znaczniki `{0}`.

## Plany

Gotowe: projekty, porty, okna, pulpity wirtualne, sesje, inne komputery (agent lub serwery bez agenta)
wbudowany terminal, strona Przegląd i nazwy okien. Dalej w kolejce: aplikacja na telefon, szybki przełącznik projektów pod skrótem klawiszowym i status Git.
Szczegóły w [docs/ROADMAP.md](docs/ROADMAP.md) (po angielsku).

## Współtworzenie

Zgłoszenia i pull requesty są mile widziane. Przed otwarciem PR uruchom `dotnet test`, a każdy nowy
tekst interfejsu dodaj do obu plików: `Strings.resx` i `Strings.pl.resx`.

## Licencja

[MIT](LICENSE)
