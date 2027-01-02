# Project-V

Virtual Intelligent Personal Assistant

## Opis projektu

Project-V to wirtualny asystent osobisty, ktorego celem jest pomoc w codziennej pracy w domu.
Docelowo projekt ma rozwijac sie w kierunku pelnego asystenta osobistego, zdolnego do
rozumienia intencji uzytkownika i wykonywania praktycznych zadan na komputerze i może w przyszłości w domu.

## Cele

- Automatyzacja prostych czynnosci wykonywanych lokalnie na komputerze.
- Rozpoznawanie intencji uzytkownika i mapowanie ich na akcje.
- Stopniowe przejscie od polecen tekstowych do obslugi glosowej.

## Technologie

- .NET - core projektu i logika aplikacji.
- Ollama - lokalny model AI.
- Microsoft Agent Framework - rozmowa i wybor narzedzi.
- MCP - moduly jako osobne procesy.
- SQLite - rozmowa, dzienniki i zgody.
- Docker - rdzen.
- xUnit i Bruno - testy.

## Aktualny status

Etap 1 dziala: rozmowa z lokalnym modelem, zgody, dwa dzienniki i cofanie. Rdzen dziala w Dockerze, a wezel w Windows.
Etap 2 tez dziala. Skrot Win+Alt+V otwiera pasek, a okno pokazuje cala rozmowe, kroki, kolejke, dziennik i ustawienia.
Moduly: `apps` otwiera i zamyka programy, `system` podaje stan dyskow, pamieci i karty graficznej, `reminders` przypomina o wybranej porze, `media` steruje Spotify, `files` szuka plikow i porzadkuje Pobrane i OneDrive, a `weather` podaje pogode z [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0).

## Uruchomienie

Potrzebne: Git, Docker Desktop, .NET SDK 10 i Ollama. Docker Desktop i Ollama musza byc uruchomione. Model zajmuje ok. 8 GB.

```powershell
git clone https://github.com/OgtShadow/Project-V
cd Project-V
ollama pull gemma4:12b
powershell -ExecutionPolicy Bypass -File scripts/install.ps1 -Model gemma4:12b
```

Skrypt tworzy `.env` z losowym tokenem, uruchamia rdzen w Dockerze i wklada V do `%LOCALAPPDATA%\Programs\ProjectV`. Potem V startuje sam po zalogowaniu
do Windows, bez okna PowerShella. Wylacznik jest w ustawieniach V. Rozmowa, dziennik i zgody zostaja w wolumenie Dockera.
Port 5780 jest dostepny tylko z tego komputera.

Aktualizacja: `git pull` i jeszcze raz `scripts/install.ps1`. Usuniecie programow: `scripts/install.ps1 -Remove`, a rdzenia: `docker compose down`.

Do pracy nad kodem sluzy `scripts/dev.ps1`. Uruchamia V prosto z repozytorium, z rozmowa w oknie PowerShella, a `exit` ja konczy.
Zamknij wtedy zainstalowanego V: ikona przy zegarze, "Zakoncz".

Symulowany dom do prob uruchamia `scripts/home.ps1`, osobno od V. To prawdziwy Home Assistant z wymyslonymi urzadzeniami, pod adresem `http://127.0.0.1:8123`.
V jeszcze nim nie steruje: modul powstanie w etapie 5.

Bez modelu dzialaja komendy: `/cofnij`, `/cofnij wszystko` (cale ostatnie polecenie), `/nowy`, `/szukaj`, `/zgody`, `/odwolaj 1`, `/dziennik`, `/kolejka` i `/karta`,
a takze najprostsze polecenia, po jednym naraz: "pauza", "nastepny utwor", "glosnosc 30", "otworz Spotify", "zamknij Spotify" i "ktora godzina?".
Model ustawia `OLLAMA_MODEL` w pliku `.env`.

## Struktura

- `src/` - jak dziala system: rdzen, wezel, uruchamianie modulow, biblioteka dla modulow i kontrakt.
- `modules/` - co system potrafi: kazdy modul w swoim katalogu.
- `tests/` - testy rdzenia, wspolne testy kontraktu modulow, modul probny i kolekcja Bruno.

## Testy

```powershell
dotnet test
```

Testy nie wymagaja modelu ani Dockera.

Endpointy sprawdza kolekcja `tests/bruno`. Uruchom `scripts/dev.ps1 -Sample`, czyli wezel z modulem probnym, a potem otworz
kolekcje w aplikacji Bruno, wybierz srodowisko `local` i uruchom folder `core`. Zapytania dzialaja w podanej kolejnosci.
Folder `ollama` wymaga dzialajacego modelu. Folder `modules/apps` otwiera prawdziwy Notatnik i wymaga wezla bez `-Sample`.
Zanim go uruchomisz, zamknij otwarte okna Notatnika.

### Porownanie modeli

Te same polskie polecenia z `tests/commands/commands.json` dla kilku modeli z Ollamy, kazde powtorzone 5 razy. Programy na komputerze
nie sa przy tym otwierane. Wyniki trafiaja do `artifacts/commands`.

```powershell
dotnet run --project tests/commands -- 5 gemma4:12b inny-model
```

## Roadmap

1. Stabilne wykonywanie komend tekstowych.
2. Rozbudowa systemu intencji i obslugi kontekstu.
3. Dodanie odpowiedzi glosowych (text-to-speech).
4. Integracja rozpoznawania mowy (speech-to-text).
5. System pluginow/akcji do latwego rozszerzania funkcji.

## Co dopisac w przyszlosci

- Lista komend i scenariuszy uzycia.