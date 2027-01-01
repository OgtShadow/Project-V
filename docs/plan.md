# Plan

**Ustalone:** nie wykonujemy pracy, która nie została najpierw zaplanowana. Zadanie wolno zacząć, gdy jest w tym pliku, ma kryteria ukończenia i zgodę użytkownika. Praca odkryta po drodze najpierw trafia tutaj.

**Ustalone:** najpierw powstaje system modułów, a zakres obejmuje wszystkie umiejętności poza telefonem. Zakres etapu 1 jest przyjęty. **Propozycja:** podział i kolejność dalszych etapów.

## Lista zadań

| Umiejętność | Moduł | Etap | Stan |
|---|---|---|---|
| System modułów | rdzeń | 1 | 1.1 na `main`, 1.2–1.4 czekają na scalenie |
| Programy | `apps` | 1 | w toku, zadanie 1.5 |
| System | `system` | 1, odczyt; 3, reszta | odczyt czeka na scalenie |
| Pliki | `files` | 2 | do zaplanowania |
| Przypomnienia | `reminders` | 2 | do zaplanowania |
| Muzyka i dźwięk | `media` | 2 | do zaplanowania |
| Pogoda (**Propozycja**, z przykładu użytkownika) | `weather` | 2 | do zaplanowania |
| Pamięć | `memory` | 3 | do zaplanowania |
| Rutyny i tryby | rdzeń | 3 | do zaplanowania |
| Discord | `discord` | 3 | do zaplanowania |
| Głos | klient głosowy | 4 | do zaplanowania |
| Dom | `home` | 5 | do zaplanowania |
| Moje dokumenty | `documents` | 6 | do zaplanowania |
| Ekran | `screen` | 6 | do zaplanowania |
| Telefon | | | pominięty na razie |

## Zasady pracy

- **Ustalone:** każdy moduł ma własną gałąź, dokumentację i testy.
- **Ustalone:** endpointy testujemy w Bruno, a kolekcja leży w repozytorium. Nowy lub zmieniony endpoint trafia do niej w tym samym pull requeście.
- **Ustalone:** w każdym zadaniu pilnujemy `.gitignore` i skilli, a powtarzające się czynności dopisujemy do właściwego skilla.
- **Propozycja:** gałęzie `modul/<nazwa>` dla modułów, `core/<temat>` dla rdzenia i `docs/<temat>` dla samej dokumentacji. Gałąź powstaje z `main`, a po scaleniu znika. Następna zmiana modułu zaczyna nową gałąź o tej samej nazwie. Dzięki temu moduły nie rozjeżdżają się z rdzeniem.
- **Propozycja:** jeden pull request dotyczy jednego modułu. Scala użytkownik.

## Etap 1. System modułów

Fundament: rdzeń w Dockerze, węzeł w Windows, rozmowa w konsoli, stałe zgody, dwa dzienniki i dwa pierwsze moduły.

| Nr | Zadanie | Gałąź | Gotowe, gdy |
|---|---|---|---|
| 1.1 | Układ katalogów, kontrakt, biblioteka `ProjectV.ModuleSdk`, rejestr modułów i wspólne testy kontraktu, uruchamiane też na GitHubie przy każdym pull requeście | `core/module-system` | rdzeń wczytuje poprawny moduł próbny, a błędny odrzuca z czytelnym powodem i działa dalej |
| 1.2 | Strażnik, stałe zgody, dziennik działań i dziennik cofania | `core/guard-journal` | każde wywołanie ma wpis, stała zgoda działa po restarcie i da się ją odwołać, a „cofnij” odwraca ostatnie odwracalne działanie |
| 1.3 | Rdzeń w Dockerze i węzeł w Windows | `core/docker-node` | `docker compose up -d` uruchamia rdzeń, węzeł zgłasza moduł próbny i sam wraca po zerwaniu połączenia, port jest dostępny tylko lokalnie i za tokenem, a kolekcja Bruno dla endpointów przechodzi lokalnie i na GitHubie |
| 1.4 | Rozmowa w konsoli z lokalnym modelem | `core/chat` | model wybiera narzędzie z rejestru, a gdy nie odpowiada, V mówi o tym i „cofnij” nadal działa |
| 1.5 | Moduł [`apps`](umiejetnosci/apps.md) | `modul/apps` | „otwórz Spotify” i „odpal notatnik” działają na docelowym komputerze, a narzędzia mają zapytania w Bruno |
| 1.6 | Szablon modułu i moduł `system`, tylko odczyt: dysk, pamięć, karta | `core/module-template`, `modul/system` | moduł `system` działa, a jego gałąź nie zmienia ani jednego pliku rdzenia |
| 1.7 | Porównanie modeli i próba całości na Windowsie, 30 poleceń po polsku | `core/stage-1-check` | wyniki trzech modeli z [architektury](architektura.md#wybór-modelu) zapisane, model wybrany |

**Do zestawu w zadaniu 1.7.** Próby z prawdziwym modelem pokazały trzy błędy, które zestaw ma wychwytywać:

| Błąd | Po poprawce instrukcji |
|---|---|
| model zapowiada sprawdzenie, ale nie używa narzędzia (2 z 11 prób) | 10 z 10 prób poprawnych |
| po odmowie jeszcze raz prosi o zgodę własnymi słowami | 5 z 5 prób poprawnych |
| zwraca się „Pan”, choć nie zna płci użytkownika | do sprawdzenia w 1.7 |

Zestaw ma 30 poleceń, a 5 z nich jest odłożonych i nie służy do poprawiania instrukcji. Każde polecenie powtarzamy co najmniej 5 razy dla każdego modelu.

**Sprawdzian etapu:** zadanie 1.6. Jeśli dodanie drugiego modułu wymaga zmiany w rdzeniu, fundament nie jest gotowy.

**Stan na 2027-01-01:** plan i struktura są przyjęte ([0015](decyzje/0015-architektura-i-plan-etapu-1.md), [0016](decyzje/0016-struktura-repozytorium.md)), a użytkownik dał zgodę na start.

| Zadanie | Stan | Próba na docelowym komputerze |
|---|---|---|
| 1.1 | na `main` | 34 testy przeszły |
| 1.2 | czeka na scalenie | 53 testy przeszły |
| 1.3 | czeka na scalenie | 62 testy i 37 zapytań Bruno przeszły; węzeł wrócił około sekundy po restarcie rdzenia |
| 1.4 | czeka na scalenie | 68 testów i 46 zapytań Bruno przeszło, w tym 2 z prawdziwym modelem |
| 1.5 | w toku | testy i 7 zapytań Bruno przeszły, także „notepad”. Próba wykryła błąd: po dwukrotnym otwarciu programu i natychmiastowym cofnięciu mógł on otworzyć się znowu, bez wpisu cofania. Poprawka czeka na próbę na Windowsie, a Spotify nie był jeszcze sprawdzony |
| 1.6 | czeka na scalenie | testy i 3 zapytania Bruno przeszły, a narzędzia podają prawdziwe wartości; moduł nie zmienił żadnego pliku rdzenia |
| 1.7 | w toku | trwa pomiar Qwena; inne modele nie są pobrane i czekają na decyzję użytkownika |

Gałęzie powstawały jedna na drugiej, więc scalamy je w kolejności numerów. Dwa testy portów działają tylko na Linuksie.

## Etap 2. Codzienny pomocnik
**Ustalone:** budowa interfejsu zaczyna się po całym etapie 1 ([0022](decyzje/0022-okno-po-etapie-1.md)).

V działa w tle. Otwiera się szybkim paskiem, a pełne okno ma kafelki i jeden ciągły czat ([0023](decyzje/0023-szybki-pasek-i-kafelki.md), [0025](decyzje/0025-pasek-tylko-do-pisania.md), [0024](decyzje/0024-interfejs-webowy.md), [0020](decyzje/0020-ciemny-wyglad.md)). Szczegóły i proponowany podział na zadania opisuje [interfejs](interfejs.md). Dochodzą moduły plików, przypomnień i muzyki, szybka ścieżka bez modelu oraz rozszerzony zestaw testowych poleceń po polsku.
- **Gotowe, gdy:** porządkowanie folderu pokazuje plan przed zmianą, „cofnij” przywraca pliki, przypomnienie przeżywa restart komputera, a model trafia we właściwe narzędzie w co najmniej 90% poleceń testowych (próg do ustalenia po pierwszym pomiarze).

## Etap 3. Pamięć i inicjatywa
Pamięć, rutyny i tryby, zadania cykliczne, podpowiedzi, Discord i pozostałe funkcje modułu `system`. Tryb pracy i tryb gry działają tu bez świateł, które dojdą w etapie 5.
- **Gotowe, gdy:** wszystko, co V pamięta, można zobaczyć i usunąć, a rutyna działa przy wyłączonym modelu.

## Etap 4. Głos po polsku
Najpierw mówienie po wciśnięciu skrótu, potem słowo wybudzające.
- **Gotowe, gdy:** te same polecenia testowe wypowiedziane na głos działają, a działania nieodwracalnego nie da się zatwierdzić przypadkowym „tak”.

## Etap 5. Dom
Połączenie z Home Assistant. Sam Home Assistant działa na osobnym, stale włączonym urządzeniu.
- **Gotowe, gdy:** V steruje wybranymi urządzeniami, a automatyzacje domowe działają także przy wyłączonym komputerze.

## Etap 6. Rozszerzenia
Dokumenty i ekran. Kolejność wybierzemy na podstawie tego, czego zabraknie w codziennym użyciu.

## Warunek dla modułów czytających obcą treść

Pierwszy moduł, który czyta treść dokumentów lub stron, musi przynieść ze sobą regułę „obca treść a stałe zgody” z [architektury](architektura.md). Według obecnego planu będzie to `documents` albo `screen` w etapie 6. Jeśli wcześniej `files` zacznie czytać zawartość plików, warunek dotyczy jego.

## Największe ryzyka

| Ryzyko | Co z nim robimy |
|---|---|
| Mały model źle rozumie polskie polecenia | zestaw testowy po polsku, porównanie modeli na nim, szybka ścieżka dla częstych poleceń |
| Za dużo narzędzi myli model | model dostaje tylko narzędzia pasujące do polecenia |
| V zrobi coś szkodliwego | pytanie przed nieodwracalnym, zgody z zakresem i odwoływane, dziennik, cofanie |
| Złośliwa treść w pliku lub na stronie steruje modelem | po wczytaniu obcej treści V pyta mimo stałej zgody na pojedyncze narzędzie |
| Model, głos i gry konkurują o 16 GB VRAM | pomiar na karcie, mowa na procesorze, „zwolnij kartę” |
| Połączenie rdzenia z węzłem zawodzi | samoczynny powrót, czytelny komunikat, test w zadaniu 1.3 |
| Repozytorium jest publiczne | dane, pamięć i prywatna konfiguracja leżą poza nim |
