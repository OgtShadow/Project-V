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
- Microsoft Semantic Kernel - rozpoznawanie intencji i orkiestracja promptow.
- System.Diagnostics.Process - uruchamianie programow i komend systemowych.
- InputSimulator - symulowanie interakcji klawiatura/mysz.
- XUnit - Testy

## Aktualny status

Etap 1, zadania 1.1 i 1.2. Rdzen znajduje moduly, sprawdza ich `module.json`, uruchamia kazdy jako osobny proces
i pomija uszkodzone z podaniem powodu. Gotowe sa tez straznik, stale zgody, dziennik dzialan i dziennik cofania,
ale rozmowa uzyje ich dopiero od zadania 1.4. Rozmowa z modelem i otwieranie Spotify dzialaja na razie po staremu,
zmienia je kolejne zadania.

## Struktura

- `src/` - jak dziala system: rdzen, uruchamianie modulow, biblioteka dla modulow i kontrakt.
- `modules/` - co system potrafi: kazdy modul w swoim katalogu.
- `tests/` - testy rdzenia, wspolne testy kontraktu modulow, modul probny i kolekcja Bruno.

## Testy

```powershell
dotnet test
```

Testy nie wymagaja modelu ani Dockera. Kolekcje `tests/bruno` otwiera sie w aplikacji Bruno, ze srodowiskiem `local`.

Rdzen szuka modulow w katalogu `modules` obok programu. Inny katalog wskazuje zmienna `PROJECTV_MODULES`, np. na modul probny:

```powershell
$env:PROJECTV_MODULES = "artifacts/sample-modules"
dotnet run --project src/ProjectV.Core
```

## Roadmap

1. Stabilne wykonywanie komend tekstowych.
2. Rozbudowa systemu intencji i obslugi kontekstu.
3. Dodanie odpowiedzi glosowych (text-to-speech).
4. Integracja rozpoznawania mowy (speech-to-text).
5. System pluginow/akcji do latwego rozszerzania funkcji.

## Docker

### Build obrazu

```bash
docker build -t project-v:dev .
```

### Uruchomienie kontenera

```bash
docker run --rm --name project-v project-v:dev
```

### Uruchomienie przez Docker Compose (app + Ollama)

```bash
docker compose up --build
```

Compose uruchamia dwie uslugi:
- `project-v` - aplikacja .NET.
- `ollama` - lokalny serwer modelu na porcie `11434`.

Aby zatrzymac:

```bash
docker compose down
```

### Uwaga dot. Ollama

Jesli Ollama dziala lokalnie na hoście, kontener zwykle powinien laczyc sie przez
`host.docker.internal` (np. `http://host.docker.internal:11434`).

## Co dopisac w przyszlosci

- Lista komend i scenariuszy uzycia.