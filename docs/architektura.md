# Architektura Project V

Architektura etapu 1 jest przyjęta ([decyzja 0015](decyzje/0015-architektura-i-plan-etapu-1.md)). **Propozycją** pozostają rozwiązania dla dalszych etapów i miejsca oznaczone tym słowem. Źródłem diagramów są bloki PlantUML w tym pliku. GitHub ich nie rysuje, dlatego w `diagramy/` leżą wygenerowane z nich podglądy SVG (`plantuml -tsvg -o diagramy architektura.md`).

## 1. Komponenty

Podgląd: [komponenty.svg](diagramy/komponenty.svg)

```plantuml
@startuml komponenty
!pragma layout smetana
skinparam componentStyle rectangle
skinparam shadowing false
title Project V: komponenty
actor "Użytkownik" as U
package "Węzeł V (program w Windows)" {
  [Klienci: konsola, okno, głos] as CLI
  [Host modułów pulpitu] as NH
  [Programy] as APPS
  [Pliki] as FILES
  [Muzyka] as MEDIA
}
package "Docker" {
  package "Kontener rdzenia" {
    [Orkiestrator] as ORCH
    [Szybka ścieżka] as FAST
    [Harmonogram] as SCHED
    [Pamięć] as MEM
    [Strażnik i zgody] as GUARD
    [Rejestr modułów] as REG
    [Dziennik działań] as LOG
    [Dziennik cofania] as UNDO
    [Przypomnienia] as REM
    [Dom] as HOME
  }
  database "SQLite\n(wolumen)" as DB
}
[Ollama\n(Windows lub kontener)] as LLM
U --> CLI
CLI --> ORCH
NH --> APPS
NH --> FILES
NH --> MEDIA
ORCH --> FAST
ORCH --> MEM
ORCH --> LLM
ORCH --> GUARD
FAST --> GUARD
SCHED --> GUARD
GUARD --> REG
GUARD --> LOG
GUARD --> UNDO
REG --> REM
REG --> HOME
REG <--> NH : narzędzia
LOG --> DB
UNDO --> DB
MEM --> DB
SCHED --> DB
@enduml
```

System ma dwie części, bo kontener nie ma dostępu do pulpitu Windows i nie otworzy w nim programu:

- **Rdzeń w Dockerze.** Rozmowa, zgody, dzienniki, pamięć i moduły, które nie potrzebują pulpitu, np. przypomnienia, dom i pogoda.
- **Węzeł V w Windows.** Mały program z oknem i modułami, które muszą działać na pulpicie: programy, pliki, muzyka, Discord, ekran.

Każdy moduł jest osobnym procesem z jawnym kontraktem w protokole MCP. Ten sam kontrakt obowiązuje po obu stronach, a pole `runsOn` mówi, gdzie moduł działa.

| Komponent | Odpowiedzialność |
|---|---|
| **Węzeł V** | łączy komputer z rdzeniem i uruchamia moduły pulpitu |
| **Klienci** | konsola, szybki pasek i okno z ikoną w zasobniku, głos. Programy w Windows, tylko wejście i wyjście |
| **Orkiestrator** | prowadzi rozmowę, wybiera ścieżkę, wywołuje narzędzia |
| **Szybka ścieżka** | rozpoznaje częste polecenia i rutyny bez modelu |
| **Strażnik i zgody** | sprawdza poziom ryzyka i stałe zgody, w razie potrzeby pyta |
| **Dziennik działań** | zapisuje każde działanie, także odrzucone i nieudane |
| **Dziennik cofania** | osobna lista działań, które da się cofnąć |
| **Harmonogram** | przypomnienia, zadania cykliczne, reakcje na zdarzenia |
| **Pamięć** | fakty i preferencje, które użytkownik może przejrzeć i usunąć |
| **Rejestr modułów** | zbiera narzędzia modułów z rdzenia i z węzłów, sprawdza kontrakt, pilnuje limitów czasu |
| **Moduły** | konkretne możliwości: programy, pliki, muzyka i dalsze |

**Dlaczego węzeł nie jest usługą Windows?** Usługi działają w odizolowanej sesji i nie otworzą okna na pulpicie użytkownika. Węzeł jest więc zwykłym programem startującym po zalogowaniu.

**Komunikacja.** To węzeł łączy się z rdzeniem, a nie odwrotnie, więc na Windowsie nic nie nasłuchuje. Kontener wystawia jeden port, `127.0.0.1:5780`, za tokenem. Węzeł utrzymuje jedno połączenie SignalR pod adresem `/node`: zgłasza nim swoje moduły i odbiera wywołania. Po rozłączeniu moduły węzła zostają na liście jako niedostępne, więc V może powiedzieć, że komputer nie jest połączony. Moduły rozmawiają ze swoim hostem przez MCP po stdio.

**Kolejne urządzenia.** Rdzeń może przyjąć kilka węzłów. Drugi komputer dostanie wtedy tylko węzeł, a polecenie „otwórz Spotify na laptopie” trafi we właściwe miejsce. Wymaga to wystawienia portu w sieci domowej i szyfrowania, więc zaplanujemy to osobno.

## 2. Przebieg polecenia

Podgląd: [polecenie.svg](diagramy/polecenie.svg)

```plantuml
@startuml polecenie
skinparam shadowing false
title Przebieg polecenia: „posprzątaj pobrane”
actor "Użytkownik" as U
participant "Klient" as C
participant "Orkiestrator" as O
participant "Szybka ścieżka" as F
participant "Ollama" as M
participant "Strażnik" as G
participant "Pliki (MCP)" as S
database "Dziennik działań" as L
database "Dziennik cofania" as UN
U -> C : „posprzątaj pobrane”
C -> O : polecenie
O -> F : znana fraza?
F --> O : nie
O -> M : rozmowa + pasujące narzędzia
M --> O : plan_cleanup(Pobrane)
O -> G : plan_cleanup
note right of G : poziom 0: odczyt
G -> S : plan_cleanup
S --> G : plan 17: 84 pliki
G -> L : zapis
G --> O : plan 17
O -> M : wynik narzędzia
M --> O : apply_plan(17)
O -> G : apply_plan(17)
note right of G : poziom 2, brak stałej zgody
G -> C : podgląd planu i pytanie
C -> U : „Przenieść 84 pliki?”
alt zgoda
  U -> C : tak
  C -> G : zgoda na plan 17
  G -> L : zapis zamiaru
  G -> S : apply_plan(17)
  S --> G : wynik i sposób cofnięcia
  G -> L : zapis wyniku
  G -> UN : wpis „cofnij plan 17”
  G --> O : gotowe
else odmowa lub brak odpowiedzi
  C -> G : odmowa
  G -> L : zapis odmowy
  G --> O : nie wykonano
end
O -> M : wynik
M --> O : odpowiedź
O --> C : odpowiedź
C --> U : podsumowanie tego, co faktycznie zrobiono
@enduml
```

## 3. Bezpieczeństwo

### Poziomy ryzyka i zgody

Ustalone: pytanie przed działaniem nieodwracalnym to uprawnienie, które użytkownik może nadać zadaniu na stałe.

| Poziom | Co obejmuje | Zachowanie | Przykład |
|---|---|---|---|
| 0 | odczyt | od razu | pogoda, wolne miejsce na dysku |
| 1 | odwracalne | od razu, z wpisem w dzienniku cofania | ścisz muzykę, otwórz program |
| 2 | nieodwracalne lub masowe | pytanie, chyba że jest stała zgoda | zamknij program, uporządkuj 84 pliki |

Po odmowie odpowiada sam rdzeń, np. „Nic nie robię, bo nie było zgody: …”, i wymienia to, co mimo odmowy zrobił. Model w takiej chwili potrafił napisać „Zamknęłam Paint.” albo jeszcze raz poprosić o zgodę słowami. Jego tekst zostaje tylko wtedy, gdy to samo polecenie coś odczytało albo się nie udało, a rdzeń dopisuje pod nim, czego nie zrobiono.

Przy pytaniu są trzy odpowiedzi: **tak, tym razem**, **tak, zawsze dla tego zadania** i **nie**. Stała zgoda:

- dotyczy konkretnego zadania: narzędzia z zakresem (np. `files_apply_plan` tylko w folderze Pobrane) albo całej rutyny;
- jest widoczna na liście i można ją odwołać poleceniem „pokaż zgody”;
- nadaje ją wyłącznie użytkownik: w oknie, powiadomieniu V albo konsoli. Model nie ma do tego narzędzia;
- nie wyłącza dziennika.

### Rutyny

Zbudowane w zadaniu 3.3. Rutyna to lista od 1 do 20 kroków z narzędzi różnych modułów. Prowadzi ją rdzeń, więc moduły nic o niej nie wiedzą.

- **Uruchamianie.** Nazwa albo jedno z własnych zdań, napisane słowo w słowo, uruchamia rutynę od razu i bez modelu. Wielkość liter, polskie znaki i „proszę” nie mają znaczenia. Inne słowa, np. „zaczynamy pracę, ale bez muzyki”, rozumie model: widzi listę rutyn i może jedną uruchomić, także z pominięciem kroków.
- **Pominięcie kroku.** „Tryb pracy bez 2 i 3” pomija kroki o tych numerach, także bez modelu. Okno wysyła takie samo zdanie, gdy krok jest odznaczony. Jeśli żaden z pozostałych kroków nie wymaga zgody, V nie pyta.
- **Miejsce na słowo.** Krok może mieć w argumencie jedno miejsce w klamrach, np. `{gra}`. Wypełnia je koniec zdania: „tryb gry Factorio”. Bez niego V pyta „Gra?” i niczego nie uruchamia. Stała zgoda na taką rutynę dotyczy podanego słowa.
- **Gotowe rutyny (zadanie 3.5).** Przy pierwszym starcie V dodaje „tryb pracy”, „koniec pracy” i „tryb gry” ([0030](decyzje/0030-tryb-pracy-i-gry.md), [0037](decyzje/0037-rutyna-koniec-pracy.md)). Robi to raz, więc zmienione i usunięte nie wracają. Kroki są w `src/ProjectV.Core/Routines/starter.json`.
- **Zgoda.** Jeśli któryś krok ma poziom 2, V pyta raz o całą rutynę i pokazuje wszystkie kroki. Stała zgoda obejmuje tylko tę rutynę, a nie jej narzędzia osobno, i przestaje działać po każdej zmianie nazwy lub kroków. Zmiana samych zdań jej nie rusza. Zgodę odwołuje się tak jak pozostałe.
- **„Zawsze pytaj”.** Krok z tym znacznikiem ma własne pytanie, mimo zgody na całość. Odmowa pomija tylko ten krok.
- **Błędy i cofanie.** Kroki nie zależą od siebie, więc nieudany nie zatrzymuje reszty, a V na końcu go wymienia. „Cofnij wszystko” i przycisk pod odpowiedzią cofają całą rutynę od ostatniego kroku i mówią, czego nie da się cofnąć.
- **Tworzenie.** „Zapisz to jako rutynę tryb pracy” zapisuje to, co zrobiło ostatnie polecenie, bez kroków nieudanych i samego odczytu. W oknie (zadanie 3.4) listę układa się z tego, co V ostatnio zrobił, więc nie trzeba znać narzędzi ani ich argumentów. Model nie ma narzędzia, które tworzy, zmienia lub usuwa rutynę.
- **Czego rutyna nie przyjmie.** Narzędzi, które tylko odczytują, oraz wykonania planu, np. `files_apply_plan`, bo plan jest za każdym razem inny.
- **O stałej porze (zadanie 3.6).** „W dni robocze o 8 tryb pracy” albo wybór dni i godziny w edytorze. „Nie uruchamiaj sam tryb pracy” wyłącza porę. Oba zdania działają bez modelu, a czas jest czasem komputera, także po zmianie na letni i zimowy.
  - Rdzeń sprawdza pory co 15 sekund i wstawia nazwę rutyny do kolejki, jakby napisał ją użytkownik. Zgody, dziennik i cofanie działają więc tak samo: bez stałej zgody V pyta i nic nie robi, dopóki nie dostanie odpowiedzi.
  - Gdy V albo komputer był wyłączony, rutyna spóźniona do godziny rusza zaraz po starcie, a bardziej spóźniona tylko pokazuje powiadomienie z przyciskiem „Uruchom”. Po kilku dniach przerwy liczy się jedynie ostatnia pora.
  - Gdy brakuje narzędzia, np. moduł jeszcze startuje, V czeka na nie do godziny, a potem też tylko pyta.
  - Rutyna z miejscem na słowo nie może mieć pory, bo nikt nie poda słowa.
- **Propozycja:** usunięcia rutyny nie da się cofnąć, więc przycisk w oknie prosi o drugie kliknięcie.

### Karta wolna aż do

Zbudowane w zadaniu 3.5. „Zwolnij kartę” usuwa model z pamięci karty raz, a „zwolnij kartę do zamknięcia Factorio”, „do 22:30” albo „na dwie godziny” trzyma ją wolną do tego czasu.

- **W tym czasie** działają gotowe zdania, także z nazwą, np. „zamknij Spotify”, oraz komendy i rutyny. Gdy polecenie wymaga modelu, V pyta, czy go wczytać. Zgoda kończy rezerwację, a odmowa zostawia kartę wolną. Dotyczy to też kolejki. Rozmowa nie jest wtedy streszczana.
- **Koniec.** Rezerwację kończą: warunek, „koniec grania”, „cofnij” albo przycisk w Ustawieniach. Model wczytuje się dopiero przy następnym poleceniu. Restart rdzenia też ją kończy.
- **Zamknięcie programu** sprawdza moduł, który ma w `module.json` pole `running`. Rdzeń pyta go co 15 s i kończy po trzech odpowiedziach „nie działa” z rzędu, bo program startowy potrafi zniknąć na chwilę przed grą. Na pierwsze uruchomienie czeka do 10 minut.
- **Gry.** Moduł `apps` porównuje tylko nazwy działających procesów z nazwą z menu Start. Nie zagląda do pamięci gry. **Otwarte:** League of Legends między meczami ma tylko klienta o innej nazwie, więc rezerwacja może się wtedy skończyć. Sprawdzi to próba na komputerze.
- `card_mode` to narzędzie rdzenia, a nie modułu, bo żaden moduł nie decyduje o modelu. Może być krokiem rutyny.

### Trzy stany karty

Zbudowane w zadaniu 3.12 ([0039](decyzje/0039-trzy-stany-karty.md)). `card_mode` wybiera stan i czas, a mechanizm „aż do” jest ten sam co wyżej.

| Stan | Model | Kontekst |
|---|---|---|
| pełny | `OLLAMA_MODEL` w całości na karcie | `OLLAMA_CONTEXT`, cała rozmowa ze streszczeniem |
| oszczędny | `OLLAMA_LEAN`, np. `gemma4:12b@20`, czyli 20 warstw na karcie, a reszta na procesorze | 8192 tokeny: narzędzia, krótkie fakty i dwie ostatnie wymiany, bez streszczenia |
| bez modelu | nie ma go w pamięci karty | działają gotowe zdania, komendy i rutyny |

- **Wybór.** Opis narzędzia tłumaczy modelowi wszystkie trzy stany, a w stanie oszczędnym model wie też, że jest włączony i do kiedy. Zdania „tryb oszczędny”, „pełny tryb” i „zwolnij kartę” działają bez modelu. W Ustawieniach są przyciski.
- **Stan dla gry.** V zapisuje ostatni wybór dla każdego programu. Gdy polecenie albo rutyna podaje tylko grę, obowiązuje ten wybór, a za pierwszym razem stan „bez modelu”.
- **Zmiana w trakcie** zachowuje koniec: „tryb oszczędny” przy karcie wolnej do zamknięcia Factorio trwa do zamknięcia Factorio. Bez podanego czasu stan oszczędny trwa do odwołania albo do restartu rdzenia.
- **Pytanie w trakcie gry (zadanie 3.12a).** Gdy karta ma być wolna, a polecenie wymaga modelu, V proponuje wczytanie modelu oszczędnego i podaje, ile karty zajmie. Po zgodzie odpowiada nim na to jedno polecenie, zwalnia kartę, a rezerwacja trwa dalej. Następne takie polecenie pyta znowu. Kto chce rozmawiać dłużej, mówi „tryb oszczędny”.
- **Rozmowa** zapisuje się w całości, więc po powrocie do stanu pełnego V znów ją pamięta. W stanie oszczędnym nie jest streszczana.
- **Pamięć RAM.** Warstwy poza kartą trafiają do pamięci komputera, więc przy dużej grze może jej zabraknąć. V mówi wtedy, że model się nie wczytał, najpewniej z braku pamięci. Sama Ollama podaje tylko, że jej proces się zakończył.
- Zmiana stanu usuwa model z pamięci karty po odpowiedzi, a następne polecenie wczytuje właściwy. Pierwsza odpowiedź po zmianie trwa więc dłużej.

### Podpowiedzi

Zbudowane w zadaniu 3.8. Układa je kod, a nie model.

- Rdzeń szuka co 20 minut, a pierwszy raz 20 minut po starcie. Pyta moduły z polem `hints` i sam szuka w dzienniku powtarzanych czynności.
- **Najwyżej jedna naraz i jedna dziennie.** Następnej nie ma, dopóki poprzednia czeka. Zamknięty temat milczy przez tydzień, także po użyciu przycisku. Nad grą i filmem podpowiedź czeka tak jak inne powiadomienia.
- **Powtarzane czynności.** Gdy te same co najmniej dwie rzeczy padły razem (z przerwą do 10 minut) w trzech różnych dniach z ostatnich 14, V proponuje z nich rutynę. Liczą się tylko polecenia użytkownika, a nie kroki rutyn. Przycisk zapisuje ją pod nazwą „mój zestaw”, a nazwę zmienia się w dziale „Rutyny”.
- **Wyłączenie:** Ustawienia, „Podpowiedzi”. Moduł wyłączony też niczego nie podpowiada.

### Wyłączanie modułów

Zbudowane w zadaniu 3.4. Moduł wyłączony w Ustawieniach znika z narzędzi modelu i z gotowych zdań, a rdzeń odrzuca każde wywołanie jego narzędzia, także z rutyny i z `uses` innego modułu. Wybór jest w tabeli `setting` i przetrwa restart.

- To, co moduł zrobił wcześniej, nadal da się cofnąć.
- Model nie widzi też faktów z wyłączonego modułu, np. z pamięci. Użytkownik nadal widzi je w Ustawieniach i może je usunąć.
- **Propozycja:** proces modułu działa dalej, więc ustawione wcześniej przypomnienia przyjdą. Wyłączenie ma ograniczać V, a nie gubić to, o co już poproszono.

Podgląd: [dzialanie.svg](diagramy/dzialanie.svg)

```plantuml
@startuml dzialanie
!pragma layout smetana
skinparam shadowing false
hide empty description
title Cykl życia działania
state "Zgłoszone" as Z
state "Ocenione" as O
state "Czeka na zgodę" as C
state "Wykonywane" as W
state "Odrzucone" as X
state "Wykonane" as D
state "Nieudane" as E
state "Cofnięte" as R
[*] --> Z
Z --> O : strażnik sprawdza\npoziom i zgody
O --> W : poziom 0 lub 1,\nalbo stała zgoda
O --> C : poziom 2\nbez stałej zgody
C --> W : tak, tym razem\nlub zawsze
C --> X : nie lub brak odpowiedzi
W --> D : sukces
W --> E : błąd lub limit czasu
D --> R : „cofnij”,\njeśli odwracalne
@enduml
```

### Połączenia sieciowe

Ustalone: V nie pyta o zgodę na zwykłe połączenia, np. sprawdzenie pogody. Zasada dotyczy umiaru: z sieci korzysta tylko to zadanie, które jej potrzebuje.

- Moduł, który łączy się z internetem, wymienia adresy w `module.json`. To informacja dla osoby przeglądającej kod, a nie pytanie do użytkownika.
- Moduł wysyła tylko to, czego wymaga zadanie. Do pogody wystarczy miejscowość.
- Połączenia przychodzące powstają tylko tam, gdzie zadanie ich wymaga. Jedyny zaplanowany port to połączenie węzła z rdzeniem na `127.0.0.1`.
- Ollama domyślnie [słucha tylko na 127.0.0.1](https://docs.ollama.com/faq). Jej funkcje chmurowe wyłączymy ustawieniem `OLLAMA_NO_CLOUD=1`.

### Reguły

- **Poziom zapisuje się w `module.json`, a nie ustala go model ani serwer MCP.** Plik przechodzi przegląd w pull requeście, a użytkownik może poziom zmienić w swojej konfiguracji. Narzędzie bez poziomu dostaje 2. Prototyp ufa dziś oznaczeniu „tylko odczyt” podawanemu przez serwer, więc zmieniamy to w etapie 1.
- **Zgoda dotyczy dokładnie pokazanego działania.** Jeśli od podglądu zmieniły się argumenty, V pyta ponownie.
- **Obca treść a stałe zgody.** Gdy model czyta treść dokumentu lub strony, może tam trafić na ukryte polecenie. W takim zadaniu stała zgoda na pojedyncze narzędzie nie działa i V pyta. Nie dotyczy to rutyn, które mają ustalone kroki, ani prostych danych, takich jak pogoda. Działa to od zadania 3.1: moduł oznacza takie narzędzie polem `foreign`, a po jego użyciu stałe zgody nie liczą się do końca polecenia, także przy planowaniu kolejki. Pytanie mówi, dlaczego się pojawia. Przy następnym poleceniu model nie widzi już tej treści, tylko to, co V o niej powiedział, więc ukryte polecenie nie może na nic zaczekać. Gdy treść jest znów potrzebna, model czyta ją jeszcze raz. Dziś żaden moduł nie czyta takiej treści, a regułę sprawdza moduł próbny. Nazwy plików też są obcym tekstem, ale ryzyko jest małe: moduł `files` niczego nie usuwa ani nie wysyła, wykonuje tylko pokazany plan i da się go cofnąć.
- **Foldery z listy.** Moduł plików działa tylko w dozwolonych folderach: Pobrane i OneDrive ([0028](decyzje/0028-moduly-etapu-2.md)). Na razie niczego nie usuwa, nawet do Kosza.
- **Bez uprawnień administratora.** Węzeł i moduły działają na zwykłym koncie, a kontener rdzenia bez uprawnień roota.

## 4. Moduły

Ustalone: moduły są od siebie niezależne, najwyżej udostępniają sobie narzędzia, a każdy ma własną gałąź, dokumentację i testy.

### Zasady niezależności

1. Moduł zależy tylko od małej biblioteki `ProjectV.ModuleSdk`. Nie zna rdzenia ani innych modułów.
2. Moduł nie czyta danych innego modułu i nie wywołuje go bezpośrednio. Narzędzia trafiają do wspólnego rejestru w rdzeniu.
3. Narzędzia różnych modułów zwykle łączy model albo rutyna. Gdy moduł sam potrzebuje cudzego narzędzia, wpisuje je w `uses` i prosi o wywołanie rdzeń, nigdy drugi moduł. Każde wywołanie przechodzi przez strażnika i dziennik. Pierwszym takim modułem jest `media`: gdy Spotify jest zamknięte, potrzebuje `apps_open`.
4. Usunięcie lub awaria modułu nie psuje pozostałych. Znikają tylko jego narzędzia, a moduł, który ich używał, zgłasza brak i działa dalej.

### Co składa się na moduł

```text
modules/<nazwa>/module.json     kontrakt
modules/<nazwa>/src/            kod
modules/<nazwa>/tests/          testy
docs/umiejetnosci/<nazwa>.md    dokumentacja
tests/bruno/modules/<nazwa>/    zapytania do narzędzi modułu
```

### Plik module.json

```json
{
  "name": "files",
  "version": "1.0.0",
  "description": "Wyszukiwanie i porządkowanie plików",
  "runsOn": "desktop",
  "command": "ProjectV.Modules.Files",
  "timeoutSeconds": 300,
  "network": [],
  "folders": ["Pobrane", "OneDrive"],
  "tools": {
    "files_find": { "risk": 0, "title": "Szukanie plików: {name}" },
    "files_plan_cleanup": { "risk": 0, "title": "Plan porządków w folderze {folder}" },
    "files_show_plan": { "risk": 0, "title": "Pokazanie planu" },
    "files_apply_plan": {
      "risk": 2, "title": "Przeniesienie plików z folderu {folder}", "button": "Przenieś",
      "preview": "files_show_plan", "undo": "files_undo_plan", "scope": ["folder"]
    },
    "files_undo_plan": { "risk": 1, "title": "Przywrócenie plików z planu nr {plan}" }
  }
}
```

- Nazwa modułu to małe litery i cyfry, bez myślników. Od niej zaczyna się nazwa każdego narzędzia, więc nie ma kolizji.
- Nieznane pole jest błędem, więc literówka nie zamieni się po cichu w wartość domyślną.
- `runsOn` ma wartość `core` (kontener rdzenia) albo `desktop` (węzeł w Windows). Domyślnie `core`, bo taki moduł łatwiej wdrożyć.
- `network` to lista adresów, z którymi moduł się łączy, np. `["api.example.org"]`. Od zadania 5.2a wpis `"setting:address"` oznacza adres podany przez użytkownika. Leży on w danych modułu, a nie w repozytorium, i Ustawienia piszą o nim „adres podany przez użytkownika”.
- Od etapu 2 narzędzie ma też opis dla użytkownika. Przykład wyżej jest skrócony, a całość jest w `modules/files/module.json`:
  - `title`: polski opis, także z parametrami. Zapis `{change:+}` pokazuje liczbę ze znakiem, np. „+20”. Testy kontraktu go wymagają.
  - `button`: napis na przycisku zgody, tylko dla poziomu 2.
  - `preview`: narzędzie poziomu 0, którego tekst pokazuje pytanie o zgodę. Plan opisuje więc moduł, a nie model, i model nie może go przekręcić.
- `phrases` (etap 2, opcjonalne, tylko przy narzędziach, które coś robią) to gotowe zdania z argumentami, np. `"ciszej": { "change": -20 }`. To **szybka ścieżka**: takie zdanie, napisane słowo w słowo, V wykonuje od razu, bez modelu. Zgoda, dziennik i cofanie działają bez zmian.
  - Jeden argument może pochodzić ze zdania: `"głośność {percent}"`. Liczba działa zawsze, a dowolny tekst, np. `"zamknij {name}"`, dopiero wtedy, gdy model nie odpowiada, bo model lepiej rozumie odmianę i złożone polecenia.
  - Zdanie z kilkoma czynnościami („i”, „potem”, przecinek) zawsze czeka na model. Gdy gotowe zdanie się nie uda, próbuje jeszcze model.
  - W pamięci rozmowy zostaje wywołanie narzędzia, więc model wie, co się stało.
- `foreign` (opcjonalne, przy narzędziu) mówi, że wynik zawiera tekst napisany przez kogoś innego, np. treść dokumentu, strony lub wiadomości. Nie dotyczy to nazw plików, pogody ani stanu komputera.
- `alwaysAsk` (opcjonalne, tylko przy poziomie 2, **Propozycja**) mówi, że V pyta za każdym razem: pytanie nie ma przycisku „Zawsze”, a zgoda na rutynę tego kroku nie obejmuje. Używa go włączanie kamery.
- `uses` (opcjonalne) wymienia narzędzia innych modułów, których moduł może potrzebować. Jego narzędzie zwraca wtedy błąd `ToolResult.NeedsFirst` z nazwą i argumentami tamtego, a rdzeń je uruchamia i raz powtarza wywołanie. Działa to także bez modelu. Oba działania są w dzienniku i w jednej grupie cofania. Rdzeń nie uruchomi narzędzia spoza `uses` ani takiego, które wymaga zgody (poziom 2), a bez tamtego modułu zostaje zwykły błąd.
- `upcoming` (etap 2, opcjonalne) wskazuje narzędzie poziomu 0 bez parametrów, które razem z tekstem zwraca listę „co i kiedy” (`ToolResult.WithUpcoming`). Dział „Dzisiaj” pokazuje ją jako „Nadchodzi”. Rdzeń nie wie więc nic o przypomnieniach, a kalendarz w przyszłości dołączy tak samo.
- `hints` (opcjonalne, zadanie 3.8) wskazuje narzędzie poziomu 0 bez parametrów, które razem z tekstem zwraca listę podpowiedzi (`ToolResult.WithHints`): temat, tytuł, treść i najwyżej jeden przycisk z narzędziem tego modułu. Moduł tylko zgłasza, a o tym, czy i kiedy coś pokazać, decyduje rdzeń.
- `running` (opcjonalne, zadanie 3.5) wskazuje narzędzie poziomu 0 z parametrem `name`, które mówi, czy program działa (`ToolResult.WithRunning`). Nieznany program jest błędem.
- `labels` (opcjonalne, przy narzędziu, zadanie 3.5) to polskie nazwy argumentów, których nie pokazuje `title`, np. `"in_minutes": "za minut"`. Widać je w pytaniu o zgodę i w krokach rutyny.
- `facts` (opcjonalne, zadanie 3.2) ma moduł, który przechowuje to, co V ma pamiętać o użytkowniku. Wskazuje dwa narzędzia: `list` (poziom 0, bez parametrów, zwraca `ToolResult.WithFacts`) i `delete` (poziom 1 z cofaniem, parametr `id`).
  - Rdzeń sam woła `list` przed każdym zapytaniem do modelu i dokleja na początku rozmowy te fakty, które moduł oznaczył jako będące pod ręką. O pozostałych mówi tylko, ile ich jest. Nie zapisuje tego w dzienniku, bo nic się nie zmienia.
  - Ustawienia pokazują wszystkie fakty i usuwają je narzędziem `delete`.
  - Po przeczytaniu cudzego tekstu (`foreign`) każda zmiana w takim module wymaga zgody, mimo że da się ją cofnąć. Inaczej ukryte polecenie mogłoby trafić do pamięci i działać w następnych rozmowach. Tej zgody nie da się nadać na stałe.
- `undo` wskazuje narzędzie tego samego modułu. Po działaniu, także przerwanym w połowie, moduł zwraca w metadanych wyniku (`projectv/undo`) argumenty potrzebne do cofnięcia. Trafiają one do dziennika cofania, a model ich nie widzi. Moduł, który zmienia wiele rzeczy naraz, zapisuje dane do cofnięcia przed każdą zmianą, więc po awarii w połowie da się odwrócić to, co już zrobił.
- **Propozycja:** `scope` to opcjonalna lista argumentów, które ograniczają stałą zgodę, np. `["folder"]`. Bez tego pola, albo gdy w wywołaniu brakuje takiego argumentu, zgoda obejmuje tylko wywołanie z identycznymi argumentami. Moduł sam sprawdza, czy reszta argumentów mieści się w zakresie, np. czy plan 17 dotyczy tego folderu. Pusta lista jest błędem.
- Para `files_plan_cleanup` i `files_apply_plan` to wzorzec dla większych zmian. Pierwsze narzędzie tylko liczy i zwraca identyfikator planu, drugie wykonuje dokładnie ten plan. Model nie przepisuje listy 84 plików, więc nie może się w niej pomylić.

### Wykrywanie i uruchamianie

- Kompilacja odkłada gotowy moduł razem z `module.json` do `artifacts/modules/<nazwa>/`. Wspólne ustawienia są w `Directory.Module.props`.
- Rdzeń szuka modułów w katalogu `modules` obok programu albo w miejscu wskazanym przez zmienną `PROJECTV_MODULES`.
- Moduł nie dziedziczy zmiennych środowiskowych programu, który go uruchamia, więc nie widzi tokenu.

### Dodanie modułu

Podgląd: [modul.svg](diagramy/modul.svg)

```plantuml
@startuml modul
skinparam shadowing false
title Dodanie nowego modułu
start
:Wpis w docs/plan.md:\ncel, narzędzia, kryteria;
if (użytkownik zaakceptował?) then (nie)
  :Poprawa planu albo odłożenie;
  stop
else (tak)
endif
:Gałąź modul/<nazwa> z main;
:Szkielet z szablonu:\nkontrakt, kod, testy, dokument;
:Kod, testy i dokumentacja;
:Wspólne testy kontraktu;
:Próba na komputerze docelowym;
:Pull request: jeden moduł;
:Przegląd i scalenie przez użytkownika;
:Rejestr sam wykrywa moduł\npo ponownym uruchomieniu;
stop
@enduml
```

Jeśli nowy moduł wymaga zmiany w rdzeniu, to znak, że kontraktowi czegoś brakuje. Taką zmianę planujemy i scalamy wcześniej, na osobnej gałęzi `core/<temat>`.

### Wspólne testy kontraktu

Każdy moduł przechodzi ten sam zestaw: poprawny `module.json`, zgodność listy narzędzi z kodem, nazwy i opisy, poziomy ryzyka, działające `undo`, start bez innych modułów, brak otwartych portów oraz obecność testów i dokumentacji. Działanie cofania sprawdzają testy rdzenia na module próbnym, a każdy prawdziwy moduł testuje własne `undo`.

Cudze moduły na razie nie są dopuszczone. Zwykły proces ma uprawnienia użytkownika, więc najpierw potrzebna byłaby izolacja procesu.

## 5. Dane

Baza SQLite leży w nazwanym wolumenie Dockera `core_data`, czyli poza repozytorium i poza OneDrive. Do przenosin na inne urządzenie służy [kopia zapasowa](#kopia-zapasowa). Węzeł trzyma w `%LOCALAPPDATA%\ProjectV` tylko swoją konfigurację i token.

| Tabela | Najważniejsze pola |
|---|---|
| `message` (etap 2) | numer, rodzaj (użytkownik, V, streszczenie, nowy temat), treść, czas, to, co pamięta model (z użyciem narzędzi), tokeny, zakres streszczenia, rozmiar |
| `action` | identyfikator korelacji, źródło, narzędzie, argumenty, poziom, decyzja, wynik |
| `undo_entry` | działanie, którego dotyczy, narzędzie i argumenty cofnięcia, grupa, stan: dostępne, cofnięte, nieaktualne |
| `grant` | zadanie, zakres, kiedy nadano, czy odwołano |
| `notice` (etap 2) | powiadomienie modułu, treść, przycisk, czy je zamknięto, a od etapu 3 także do kiedy ma sens (`until`) |
| `task_queue` (etap 2, **Propozycja**) | polecenie, kolejność, stan: czeka, w toku, zakończone, pominięte; czas dodania |
| `memory` | treść, skąd pochodzi, kiedy zapisano |
| `schedule` | termin lub reguła, działanie, ostatnie wykonanie |
| `routine` (etap 3) | nazwa, zdania, które ją uruchamiają, lista kroków z argumentami i znacznikiem „zawsze pytaj” |

W etapie 1 rozmowy są tylko w pamięci rdzenia, najwyżej 20, i znikają po jego restarcie. Zapis jednej ciągłej rozmowy dochodzi z interfejsem w etapie 2 ([0023](decyzje/0023-szybki-pasek-i-kafelki.md)).

### Dwa dzienniki

Ustalone: do dziennika trafia wszystko, a działania odwracalne mają osobny dziennik. Działanie nieodwracalne ma więc tylko wpis w `action`, a odwracalne także w `undo_entry`. Propozycja działania:

- „Cofnij” odwraca ostatnie dostępne działanie, a „cofnij tryb pracy” całą grupę, od ostatniego kroku.
- Cofnięcie to też działanie, więc ma własny wpis w dzienniku.
- **Propozycja:** cofnięcie nie wymaga pytania, bo zleca je użytkownik. Gdy moduł odmówi, bo stan się zmienił, wpis staje się nieaktualny. Gdy moduł nie odpowie, cofnięcie można powtórzyć.
- **Propozycja:** działania niedokończone przy zatrzymaniu rdzenia są zamykane po jego starcie. Czekające na zgodę wygasają, a wykonywane dostają stan „nieudane” z uwagą, że mogły się wykonać.
- Przed cofnięciem moduł sprawdza, czy stan się nie zmienił. Jeśli plik w międzyczasie przeniesiono, V mówi o tym i niczego nie nadpisuje.

### Kopia zapasowa

Ustalone jest samo zadanie 3.13 ([0041](decyzje/0041-kopia-i-zaznaczony-tekst.md)). Szczegóły to **Propozycja, tak zbudowano**:

- Okno V raz dziennie pobiera z rdzenia jeden plik zip (`GET /backup`) i zapisuje go w folderze wybranym przez użytkownika. Zostaje 7 ostatnich kopii, a innych plików w tym folderze V nie rusza. Bez wybranego folderu kopii nie ma.
- W pliku jest cała baza (rozmowa, dzienniki, zgody, rutyny, ustawienia) i dane modułów działających w rdzeniu (pamięć, przypomnienia, miejsce dla pogody). Nie ma tokenu z `.env` ani danych modułów z komputera, bo te mogą trzymać klucze, np. do Discorda. Plik nie jest zaszyfrowany. Gdy folder wygląda na chmurę, Ustawienia mówią, że kopie opuszczą komputer.
- Nieudana kopia daje powiadomienie, po jednym na każdy nowy problem, a powód zostaje w Ustawieniach. Następna próba jest po pół godziny. Gdy rdzeń nie działa, V tylko czeka, bo mówi o tym już ikona.
- „Przywróć” w Ustawieniach najpierw robi kopię obecnego stanu, więc przywrócenie da się cofnąć tak samo. Rdzeń sprawdza plik (`POST /restore`), odkłada go i kończy pracę. Docker uruchamia go ponownie, a rdzeń podmienia pliki, zanim ktokolwiek je otworzy. Poprzednie dane leżą do następnego przywrócenia w `before-restore`. Kopia z nowszej wersji V jest odrzucana.
- Po utracie wolumenu albo na nowym komputerze wystarczy wskazać folder ze starymi kopiami i nacisnąć „Przywróć”.
- Folder i ostatni problem są w `%LOCALAPPDATA%\ProjectV\backup.json`, a nie w rdzeniu, żeby przetrwały utratę wolumenu.
- Model nie ma narzędzia do kopii ani do przywracania.

### Przechowywanie

Nagrań głosu nie zapisujemy. W ustawieniach jest limit miejsca na zapisy, a po jego osiągnięciu V usuwa najstarsze czaty ([0029](decyzje/0029-limit-miejsca-na-zapisy.md)). Pamięć zapisuje się tylko na polecenie albo po potwierdzeniu.

Ustalone zasady limitu:

- Na start 1 GB.
- Samo usuwa się tylko to, co jest czatem. Najstarsze wiadomości znikają po cichu, bez uprzedzania. Nie są już w kontekście, więc rozmowa na tym nie traci.
- Zgody, pamięć, rutyny i wszystkie inne dane usuwa wyłącznie użytkownik. Limit nie obejmuje więc dzienników.

**Propozycja:** po osiągnięciu limitu znika naraz najstarsze 5% wiadomości. SQLite używa zwolnionego miejsca ponownie, więc plik dalej nie rośnie. Miejsce wraca do systemu dopiero wtedy, gdy użytkownik zmniejszy limit tak, że coś trzeba usunąć. Limit mierzy teksty rozmowy, więc plik na dysku może być trochę większy.

## 6. Wdrożenie

Podgląd: [wdrozenie.svg](diagramy/wdrozenie.svg)

```plantuml
@startuml wdrozenie
!pragma layout smetana
skinparam shadowing false
title Wdrożenie docelowe
node "Komputer z Windows" as PC {
  node "Sesja użytkownika" as S {
    [Węzeł V: okno, głos] as N
    [Moduły pulpitu] as DM
  }
  node "Docker Desktop" as D {
    [Kontener rdzenia\n+ moduły core] as V
    database "Wolumen z danymi" as DB
    [Kontener Ollama\n(opcjonalny)] as OC
  }
  [Ollama w Windows\n(obecnie)] as OL
}
node "Urządzenie stale włączone\n(etap 5, prawdziwy dom)" as HAB {
  [Home Assistant] as HA
}
N --> DM : MCP / stdio
N --> V : 127.0.0.1, token
V --> DB
V --> OL : HTTP
V ..> OC : albo
V --> HA : REST i WebSocket, token
@enduml
```

Etap 5 zaczyna się od symulowanego domu ([0036](decyzje/0036-symulowany-dom.md)). Home Assistant działa wtedy jako kontener obok rdzenia, włączany profilem `home`, a jego strona jest dostępna tylko pod `127.0.0.1:8123` ([0038](decyzje/0038-plan-symulowanego-domu.md)). Osobne urządzenie dochodzi dopiero z prawdziwym domem.

**Nowe urządzenie** wymaga dwóch kroków: `docker compose up -d` dla rdzenia i uruchomienia węzła. Dwa warianty modelu:

| Wariant | Kiedy |
|---|---|
| Ollama zainstalowana w Windows | obecny komputer, bo już tam działa |
| Ollama jako dodatkowy kontener w tym samym `docker-compose.yml` | nowe urządzenie. Na Windowsie karta w kontenerze [wymaga NVIDII i WSL 2](https://docs.docker.com/desktop/features/gpu/) |

Obu naraz nie uruchamiamy, bo zajmują ten sam port i kartę.

**Instalacja i start z Windows** (etap 3, zadanie 3.11). `scripts/install.ps1` buduje V i wkłada go do `%LOCALAPPDATA%\Programs\ProjectV`, każdą wersję do osobnego folderu, bo Windows nie pozwala podmienić plików w użyciu. Ten sam skrypt aktualizuje V: buduje nową wersję, dopiero potem zamyka starą i uruchamia nową. `.env`, baza i zgody zostają.

- Po zalogowaniu startuje program okna, ze zwykłego wpisu autostartu użytkownika (`HKCU\...\Run`). Nie jest to usługa Windows, bo usługa nie otworzy okien programów. Wyłącznik w Ustawieniach i w Menedżerze zadań to ten sam przełącznik.
- Program okna uruchamia węzeł w tle i podnosi go po awarii. Węzeł kończy się razem z nim, także po nagłym zamknięciu, więc nigdy nie działają dwa. To, co pisze, trafia do `%LOCALAPPDATA%\ProjectV\node.log`.
- Docker Desktop i Ollama mają własny autostart, a V nie zmienia ich ustawień. Gdy 20 sekund po zalogowaniu któryś nie działa, V go uruchamia. Mówi o tym opis przełącznika w Ustawieniach.
- Zanim Docker wstanie, V odpowiada, że czeka na niego, i łączy się sam.
- Drugie uruchomienie V otwiera okno tego, który już działa.

**Cena Dockera.** Docker Desktop musi działać w tle i zajmuje pamięć RAM, a do V dochodzi połączenie między rdzeniem i węzłem. W zamian rdzeń uruchamia się wszędzie tak samo i zadziała też na Linuksie lub domowym serwerze. Gdy rdzeń nie działa, węzeł mówi o tym wprost.

## 7. Technologie

| Obszar | Wybór | Uzasadnienie i status |
|---|---|---|
| Język | C# / .NET 10 | język dotychczasowego kodu |
| Agent | Microsoft Agent Framework | ma [wbudowane potwierdzanie narzędzi](https://learn.microsoft.com/en-us/agent-framework/agents/tools/tool-approval), użyty w etapie 1 |
| Moduły | MCP, oficjalne SDK dla C# | użyte w etapie 1 |
| Model | Gemma 4 12B przez Ollamę ([0034](decyzje/0034-gemma-4-12b.md)) | patrz [wybór modelu](#wybór-modelu) |
| Wdrożenie | Docker Compose i osobny węzeł | rdzeń w kontenerze, pulpit poza nim |
| Dane | SQLite | jeden plik, bez serwera |
| Szybki pasek, okno i ikona w zasobniku | technologia webowa ([0024](decyzje/0024-interfejs-webowy.md)); **Propozycja:** lekki program w Windows z WebView2 i jeden wspólny interfejs webowy | łatwiejsza integracja z innymi urządzeniami; program dla Windows odpowiada za skrót, zasobnik i powiadomienia |
| Mowa na tekst | Parakeet TDT 0.6B v3 lub Whisper large-v3 | patrz niżej |
| Tekst na mowę | Piper | [cztery polskie głosy](https://huggingface.co/rhasspy/piper-voices/tree/7fb40b320b8e58e32cd7a345137cced4610b0c46/pl/pl_PL); wybór na słuch |
| Uruchamianie mowy | sherpa-onnx | [pakiet dla .NET](https://www.nuget.org/packages/org.k2fsa.sherpa.onnx), więc może obejdzie się bez Pythona; do sprawdzenia w etapie 4 |
| Słowo wybudzające | własny model openWakeWord albo LiveKit WakeWord | patrz [słowo wybudzające](#słowo-wybudzające) |
| Discord | lokalne RPC Discorda | [pozwala dołączyć do kanału głosowego](https://docs.discord.com/developers/topics/rpc). Aplikacja bez zatwierdzenia działa tylko dla kont z listy testerów, więc trzeba założyć własną aplikację i dodać do niej swoje konto |
| Dom | Home Assistant przez REST i WebSocket ([0038](decyzje/0038-plan-symulowanego-domu.md)) | wystarczy token konta bez uprawnień administratora, co potwierdziła próba w zadaniu 5.1. Narzędzia serwera MCP nie mają naszych poziomów ryzyka i cofania |

### Wybór modelu

Qwen nie jest rodziną tylko do programowania. Do kodu służą osobne modele z dopiskiem „Coder”, a zwykły Qwen3.5 to model ogólny. Dla V liczą się trzy rzeczy: trafny wybór narzędzia, rozumienie polskiego i rozmiar, który zostawi miejsce na kontekst.

| Model | Rozmiar w Ollamie | Za | Przeciw |
|---|---|---|---|
| **Qwen3.5 9B** | ok. 6,6 GB | [66,1 w BFCL v4 i 79,1 w TAU2, testach używania narzędzi](https://huggingface.co/unsloth/Qwen3.5-9B-GGUF) (wyniki producenta); rozumie obraz; już jest na komputerze | poza zestawem z zadania 1.7 jakość polskiego niesprawdzona |
| **Bielik 11B v3.1** | [6,7 GB](https://ollama.com/SpeakLeash/bielik-11b-v3.1-instruct) | polski model, obsługuje narzędzia, Apache 2.0 | nie znaleziono wyników dla narzędzi; kontekst 32 tys. tokenów; karta modelu nie wspomina o obrazie; [regulamin Bielika](https://www.bielik.ai/regulamin) zabrania używać modelu do „przetwarzania jakichkolwiek danych osobowych” i nie podaje wyjątku dla użycia lokalnego (sprawdzono 2027-01-01) |
| **Gemma 4 12B** | [8 GB](https://ollama.com/library/gemma4:12b) | obsługuje narzędzia, obraz i dźwięk; Apache 2.0 | nie znaleziono wyników dla narzędzi w tej wielkości |
| gpt-oss 20B | [14 GB](https://ollama.com/library/gpt-oss) | dobry w narzędziach | zajmuje prawie całą kartę, tylko tekst |

Zaczęliśmy od Qwen3.5 9B, a w zadaniu 1.7 porównaliśmy go z dwiema Gemmami na tych samych polskich poleceniach. Bielika pominęliśmy ze względu na regulamin ([0026](decyzje/0026-bez-bielika.md)). Model ustawia się w `.env`: `OLLAMA_MODEL` (domyślnie `gemma4:12b`), `OLLAMA_THINK` (domyślnie wyłączone) i `OLLAMA_CONTEXT` (domyślnie 32768, wysyłany z każdym zapytaniem), więc zmiana nie wymaga zmian w kodzie. Gdy w Ollamie jest tylko jeden model, wybiera go `dev.ps1`. Gdy jest ich kilka, przy pierwszym starcie pokazuje listę i prosi o parametr `-Model`.

**Wyniki zadania 1.7** na docelowym komputerze: 30 poleceń po 5 razy, kontekst 32 768 tokenów.

| Model | Poprawne próby | Polecenia odłożone | Mediana | Najwolniej | Pamięć karty |
|---|---|---|---|---|---|
| Qwen3.5 9B | 147 ze 150 | 24 z 25 | 1,4 s | 7,1 s | ok. 7,5 GB, zostaje ok. 3,9 GB |
| Gemma 4 12B | 150 ze 150 | 25 z 25 | 1,1 s | 4,6 s | ok. 9,5 GB, zostaje ok. 1,9 GB |
| Gemma 4 E4B | 139 ze 150 | 20 z 25 | 0,3 s | 14,8 s, tylko pierwsze polecenie | ok. 5,2 GB, zostaje ok. 6,2 GB |

Wszystkie trzy modele mieszczą się w całości na karcie. Pomiar pamięci zrobiono, gdy inne programy zajmowały ok. 5 GB.

- **Gemma 4 12B:** bez błędów, ale zdaniem użytkownika zajmuje za dużo karty. Mniejszy kontekst oszczędza tylko ok. 0,5 GB.
- **Qwen3.5 9B:** trzy błędy. Dwa razy zapowiedział działanie bez użycia narzędzia, raz użył formy „Pan/Pani”.
- **Gemma 4 E4B:** najszybsza, ale myli się stale w tych samych poleceniach. „Odpal chroma i spotify” za każdym razem próbowała zamknąć, a „potrzebuję worda” kończyła na wyszukaniu. Zestaw nie wychwycił też ośmiu pustych odpowiedzi i zmyślonych stwierdzeń, np. o braku zgody, o którą nikt nie pytał.

**Wybrana:** Gemma 4 12B, zwalniana z karty na czas gry ([0034](decyzje/0034-gemma-4-12b.md)). Ollama domyślnie sama zwalnia model po 5 minutach bezczynności.

**Ograniczenia próby:** różnica to tylko 3 próby ze 150, a zestaw nie pokazuje już słabych stron Gemmy. W etapie 2 potrzebne są trudniejsze polecenia, zwłaszcza z kilkoma krokami.

### Rozpoznawanie polskiej mowy

W [porównaniu autorów Parakeeta](https://arxiv.org/pdf/2509.14128) żaden model nie wygrywa wszędzie. Odsetek błędnych słów po polsku:

| Zbiór | Parakeet v3 | Whisper large-v3 |
|---|---|---|
| FLEURS | 7,31% | **4,74%** |
| MLS | **7,28%** | 8,88% |

Parakeet jest mniejszy, więc zacząłbym od niego na procesorze, a rozstrzygnął próbą na własnym głosie i mikrofonie.

### Pamięć karty

Zmierzone na docelowym komputerze w zadaniu 1.4: po załadowaniu Qwen3.5 9B z kontekstem 32 tys. tokenów karta zajmuje około 7,5 GB więcej. Wybrana później Gemma 4 12B zajmuje ok. 9,5 GB. Liczby pochodzą z `nvidia-smi`, bo Ollama 0.40 podaje w `/api/ps` błędny rozmiar Gemmy 4: 1,5 GB.

### Słowo wybudzające

Ustalone: V budzi zwrot, np. „hej V”, a pracę zaczyna dopiero po rozpoznaniu polecenia ([0031](decyzje/0031-budzenie-zwrotem.md)). Gotowego polskiego modelu nie znaleźliśmy (sprawdzono 2027-01-01):

| Narzędzie | Polski | Uwagi |
|---|---|---|
| [openWakeWord](https://github.com/dscripka/openWakeWord) | oficjalnie tylko angielski; własny model można wytrenować | kod Apache 2.0, gotowe modele tylko do użytku niekomercyjnego; [działa w .NET](https://www.nuget.org/packages/NanoWakeWord); ma drugi etap, który przepuszcza tylko znany głos |
| [LiveKit WakeWord](https://github.com/livekit/livekit-wakeword) | według autorów fraza może być w dowolnym języku, polskiego nie wymieniają | Apache 2.0, działa lokalnie przez ONNX; trenowanie wymaga konta LiveKit Cloud, które generuje sztuczną mowę |
| [Porcupine](https://picovoice.ai/docs/faq/porcupine/) | nie ma na liście języków | odpada |
| [sherpa-onnx KWS](https://k2-fsa.github.io/sherpa/onnx/kws/index.html) | gotowe modele tylko po chińsku i angielsku | słowa zmienia się bez trenowania |

**Długość zwrotu.** Picovoice [odradza frazy krótsze niż sześć głosek](https://picovoice.ai/docs/tips/choosing-a-wake-word/), bo trudniej je wykryć i częściej budzą przypadkiem. Użytkownik wymawia „V” jako „wi”, więc samo „V” ma dwie głoski, „ej V” cztery, „hej V” pięć, a „cześć V” sześć. Najbezpieczniejsze jest więc „cześć V”, „hej V” jest na granicy, a samo „V” raczej odpadnie.

**Propozycja:** dwa etapy. Lekki model stale czeka na zwrot, a po nim mowa na tekst zapisuje kilka sekund. Gdy w tekście nie ma zwrotu albo polecenia, V po cichu wraca do czekania i niczego nie zapisuje. Wtedy pierwszy etap może być czuły, a pomyłki odsiewa drugi. Próba przed etapem 4: 50 wywołań każdego zwrotu i kilka godzin zwykłych rozmów oraz filmów w tle. Cel to co najmniej 90% wykrytych i najwyżej jedna fałszywa reakcja dziennie.

### Próba szybkiego paska

Zmierzone w zadaniu 2.1 na docelowym komputerze: Windows 11, WebView2 Runtime 159, trzy ekrany 1920×1080, z czego jeden w skali 150%.

| Co | Wynik |
|---|---|
| Otwarcie od odebrania skrótu do narysowania paska (próg 300 ms) | mediana 24 ms, najwolniej 27 ms z 20 prób, pierwsze 183 ms, po 5 minutach przerwy 19 ms |
| Animacja podczas pisania | 144 klatki na sekundę, najdłuższa przerwa 7,2 ms |
| Pamięć | 141 MB po starcie w ukryciu, 193 MB w ukryciu po 5 minutach, 221 MB po otwarciu |
| Start w tle | 447 ms |

Skrót `Win + Alt + V` jest wolny, a przezroczysta krawędź działa na wszystkich ekranach. Wystarcza zwykłe okno Windows Forms z WebView2, bez WPF. Do sprawdzenia ręcznie zostają: prawdziwe naciśnięcie skrótu, pasek nad innymi programami i grami oraz dłuższa przerwa. Na białym tle krawędź wygląda szaro, co poprawi zadanie 2.2.

## 8. Testy i jakość

- **Testy jednostkowe i kontraktowe** nie wymagają modelu i działają przy każdej zmianie.
- **Testy endpointów** robimy w Bruno ([decyzja 0018](decyzje/0018-testy-endpointow-bruno.md)). Szczegóły niżej.
- **Zestaw poleceń po polsku:** na początek około 50 zdań, z odmianą, potocznym językiem i prośbami, których V ma odmówić. Każde ma oczekiwane narzędzie i argumenty.
- **Zestaw poleceń od zadania 2.14** ma 78 pozycji, w tym takie z kilkoma krokami. Po każdym poleceniu sprawdza też to, co zawsze jest błędem: brak odpowiedzi, surowe dane narzędzia (nazwy, JSON, angielskie słowa z wyniku) i zmyślone działanie, czyli „otworzyłem” bez udanego wywołania.
- **Zmiana modelu lub instrukcji** wymaga ponownego przejścia zestawu. Wybieramy po wynikach, a nie po rankingach.
- **Czas reakcji (cele do sprawdzenia):** szybka ścieżka poniżej 0,3 s, polecenie z jednym narzędziem poniżej 3 s, gdy model jest już w pamięci karty. Pierwszy pomiar z zadania 1.4: „cofnij” bez modelu 0,01 s, odpowiedzi modelu od 0,3 do 2,2 s, a pierwsza odpowiedź razem z ładowaniem modelu 12,6 s.

### Testy endpointów w Bruno

Jedna kolekcja leży w `tests/bruno/`. Otwiera się ją w aplikacji Bruno, a te same pliki uruchamia [Bruno CLI na GitHubie](https://docs.usebruno.com/bru-cli/github-actions/overview) przy każdym pull requeście.

- Każdy endpoint ma zapytanie z asercjami: poprawne użycie, błędne dane i brak tokenu.
- Adres jest w środowisku `local`, a token w pliku `.env` [poza repozytorium](https://docs.usebruno.com/secrets-management/dotenv-file). Obok leży `.env.example`.
- Na GitHubie rdzeń działa z modułem próbnym, bez modelu i bez Windowsa. Zapytania do modułów pulpitu uruchamiamy na docelowym komputerze.
- Moduły nie mają własnych endpointów. Ich narzędzia wywołuje się przez rdzeń, więc test przechodzi też przez zgody i dziennik.

**Propozycja** pierwszych endpointów rdzenia:

| Endpoint | Do czego |
|---|---|
| `GET /health` | stan rdzenia, modelu i węzła, bez innych danych |
| `GET /modules` | moduły, ich narzędzia i błędy wczytywania |
| `POST /tools/{nazwa}` | wywołanie narzędzia bez modelu: `200` z wynikiem albo `202` z identyfikatorem działania, które czeka na zgodę |
| `POST /actions/{id}/decision` | odpowiedź użytkownika: `once`, `always` albo `no`; po zgodzie zwraca wynik wykonanego działania |
| `GET /actions`, `GET /actions/{id}` | dziennik działań oraz stan i wynik jednego działania; od etapu 2 także `before` (starsze niż podane działanie), `undoable=true` i pole `undo` |
| `GET /undo`, `POST /undo/{id}` | dziennik cofania i cofnięcie |
| `POST /undo/groups/{id}` (etap 2) | cofa razem wszystko, co zrobiono w jednej odpowiedzi |
| `GET /grants`, `DELETE /grants/{id}` | stałe zgody i ich odwołanie |
| `POST /chat` | wiadomość do V: `message` |
| `GET /chat` | czeka na następne pytanie o zgodę albo odpowiedź |
| `POST /chat/stop` (etap 2) | przerywa bieżącą odpowiedź lub zadanie; `409`, gdy V nic nie robi |
| `GET /chat/context` (etap 2) | zajęta i cała pojemność kontekstu |
| `GET /chat/commands` (etap 2) | lista komend po `/` |
| `GET /chat/steps` (etap 2) | kroki najnowszego polecenia; `204`, gdy jeszcze żadnego nie było |
| `GET /queue`, `POST /queue` (etap 2) | kolejka i dodanie polecenia; okno wysyła tędy polecenia, a `/chat` zostaje dla konsoli |
| `DELETE /queue/{nr}`, `POST /queue/{nr}/move` (etap 2) | usunięcie polecenia i zmiana kolejności |
| `POST /queue/pause`, `POST /queue/resume` (etap 2) | wstrzymanie i wznowienie |
| `GET /messages` (etap 2) | starsze wiadomości i wyszukiwanie: `before`, `count`, `search`, `kind` (`kind=User` daje historię poleceń do podpowiedzi) |
| `GET /upcoming` (etap 2) | co nadchodzi, zebrane z modułów, które to zgłaszają, oraz najbliższe pory rutyn |
| `GET /routines`, `POST /routines`, `PUT` i `DELETE /routines/{id}` (etap 3) | rutyny z krokami, porą (`schedule`, `next`) i informacją o stałej zgodzie; zapis bez `schedule` usuwa porę; uruchamia je wiadomość z nazwą |
| `GET /routines/steps` (etap 3) | co V ostatnio zrobił, jako gotowe kroki do rutyny, najnowsze pierwsze |
| `PUT /modules/{nazwa}` (etap 3) | `{ "on": false }` wyłącza moduł, `true` go włącza; `GET /modules` podaje stan w polu `on` |
| `GET /facts`, `DELETE /facts/{moduł}/{id}` (etap 3) | co V pamięta o użytkowniku, od najnowszego, i usunięcie jednego wpisu |
| `GET /chat/storage`, `PUT /chat/storage` (etap 2) | miejsce zajęte przez rozmowę i limit w bajtach, od 50 MB do 100 GB |
| `GET /card`, `POST /card/release` (etap 2) | czy model zajmuje kartę graficzną i jej zwolnienie; `held` mówi, do kiedy trwa stan karty, a `mode`, który to stan: `full`, `lean` lub `off` (etap 3) |
| `POST /card/lean` (etap 3) | włącza stan oszczędny; trwający czas zostaje |
| `DELETE /card/hold` (etap 3) | wraca do stanu pełnego |
| `GET /hints` i `PUT /hints` (etap 3) | czy V sam coś proponuje |
| `GET /notices` (etap 2) | powiadomienia, których użytkownik jeszcze nie zamknął |
| `POST /notices/{id}/seen` (etap 2) | oznacza powiadomienie jako zamknięte |

Wszystkie poza `/health` wymagają tokenu i działają tylko na `127.0.0.1`. **Propozycja, zgoda przez HTTP.** Działanie poziomu 2 bez stałej zgody czeka 5 minut, a potem wygasa jako odrzucone. Odpowiedź dotyczy dokładnie tego działania i tych argumentów. Druga odpowiedź na to samo działanie dostaje `409`. Zgodę może przysłać tylko klient z tokenem: model nie ma do tego narzędzia, a moduły nie dostają tokenu. Dzięki temu Bruno sprawdza całą ścieżkę: pytanie, zgodę jednorazową, stałą, odmowę i wygaśnięcie.

**Propozycja, rozmowa przez HTTP.** `POST /chat` zwraca `200` z odpowiedzią albo `202` z pytaniem o zgodę: identyfikator działania, narzędzie, argumenty i to, co obejmie „zawsze”. Klient odpowiada przez `POST /actions/{id}/decision`, a potem woła `GET /chat`. Rozmowa jest jedna, więc nie ma identyfikatora. `409` oznacza, że V jeszcze odpowiada, a `204`, że nic nie czeka. Pole `modelAvailable` mówi, czy model odpowiedział.

**Propozycja, polecenia bez modelu.** Zdania z modułów opisuje [szybka ścieżka](#plik-modulejson). Rdzeń sam obsługuje też pytanie „która godzina?” oraz: „cofnij” (ostatnie działanie), „cofnij wszystko” (wszystko, co zrobiono dla ostatniej wiadomości), „pokaż zgody” i „odwołaj zgodę 1”. Model nie może ich wywołać.

Stałe połączenie węzła z rdzeniem sprawdzają testy w kodzie, a nie Bruno.

### Wiadomości i wyniki dla okna

**Propozycja, etap 2.** Potrzebuje ich [interfejs](interfejs.md), a etapu 1 nie wstrzymują.

- **Wiadomości od rdzenia:** postęp, pytanie o zgodę, przypomnienie i zmiana stanu idą stałym połączeniem okna z rdzeniem, na tym samym porcie i z tym samym tokenem. Okno ma własne połączenie `/events`, bo działa osobno od węzła. Mówi w nim tylko rdzeń, a okno odpowiada przez HTTP.
- **Powiadomienia modułów:** moduł w rdzeniu może odezwać się pierwszy. Powiadomienie czeka w rdzeniu, aż użytkownik je zamknie, więc przypomnienie nie ginie przy wyłączonym oknie. Przycisk pod nim wywołuje tylko narzędzia tego samego modułu, przez strażnika i dziennik. Widać jedno naraz, a odpowiedzi i pytania o zgodę mają pierwszeństwo. Moduły w Windows jeszcze tego nie potrafią: dojdzie to z pierwszym, który będzie tego potrzebował.
- **Dane modułu:** każdy moduł ma własny folder.
- **Czas:** strefę ustawia `PROJECTV_TIMEZONE` w `.env`, domyślnie `Europe/Warsaw`. Model nie liczy dat: przekazuje słowa, np. „jutro”, a termin wylicza moduł.
- **Historia:** wczytywanie starszych wiadomości i wyszukiwanie w nich. Usunięcie wiadomości nie usuwa wpisów z dziennika.
- **Odmowa:** liczy się tylko dla swojej wiadomości. W pamięci modelu zastępuje ją krótka notatka, co zrobiono, a na co nie było zgody, bo model potrafił powtórzyć dawne „nie było zgody” zamiast zapytać jeszcze raz. Użytkownik widzi rozmowę bez zmian.
- **Kontekst:** ile go zajęto i kiedy powstało streszczenie. Powyżej 80% V streszcza po odpowiedzi, a 4 ostatnie wymiany zostają dosłownie. Próg może się zmienić po pomiarze. Czekające pytania i kroki w toku trzyma rdzeń, więc streszczenie ich nie gubi.
- **Powtórzone polecenie:** model czasem odpowiadał „Otworzyłem notatnik.”, powtarzając poprzednią odpowiedź bez użycia narzędzia (5 z 20 prób). Gdy użytkownik powtarza polecenie słowo w słowo, rdzeń nie pokazuje więc modelowi tamtej, zamkniętej wymiany. Zostaje ona, jeśli V zakończył ją pytaniem. Użytkownik widzi całą rozmowę. Dopisek „dla tej wiadomości nic jeszcze nie zrobiono” został odrzucony, bo w pomiarze pogorszył to samo polecenie do 0 z 20.
- **Zadanie z wielu kroków:** lista kroków, postęp i zatrzymanie po bieżącym kroku. Krok jest w toku, czeka na zgodę, zrobiony, nieudany albo bez zgody. Łącznej liczby kroków nie widać, bo model wybiera następny dopiero po poprzednim. Kroki są w pamięci rdzenia, a trwały ślad ma dziennik. „Zatrzymaj” kończy też zwykłą odpowiedź. Czekające pytanie liczy się wtedy jako odmowa, a V mówi, co już zrobiono.
- **Kolejka poleceń:** działa według ustalonych zasad ([0027](decyzje/0027-kolejka-i-wygoda-pisania.md)). Propozycją jest sposób wykonania: trzyma ją rdzeń w SQLite i wykonuje jedno zadanie naraz. Okno może ją odczytać, zmienić kolejność, usunąć polecenie, wstrzymać ją i wznowić. Po restarcie jest wstrzymana, a zadanie przerwane w połowie nie rusza samo od nowa, bo część kroków mogła się już wykonać. Zgoda jednorazowa nigdy nie obejmuje całej kolejki.
- **Zgoda z wyprzedzeniem (Propozycja techniczna):** gdy V jest zajęty, rdzeń przy dodawaniu polecenia układa plan na próbę. Wolny V zaczyna od razu, więc planu nie potrzebuje. Model dostaje polecenie, odczyty działają naprawdę, a działania poziomu 1 i 2 są tylko zapisywane.
  - **Zgoda:** V pyta o zapisane działania, które jej wymagają. Przy wykonaniu zgoda obowiązuje tylko wtedy, gdy narzędzie, zakres i odcisk planu są takie same. W innym razie V pyta ponownie.
  - **Odcisk planu:** moduł liczy go z pełnego planu, bo numer planu za każdym razem jest inny, a podgląd pokazuje tylko liczby i przykłady. Narzędzie bez odcisku porównuje się po wszystkich argumentach i tekście podglądu.
  - **Krótkie polecenie:** samo pytanie albo jedno działanie poziomu 0 lub 1. Wykonuje się od razu, a gdy próba dała już odpowiedź, V jej używa i nie pyta modelu drugi raz. Działanie poziomu 1 potwierdza rdzeń własnymi słowami („Zrobione: …”), bo model odpowiadał, zanim cokolwiek się stało.
  - **Gdy planu nie da się ułożyć do końca**, bo następny krok zależy od wyniku poprzedniego, V pyta o to, co już wie, a o resztę dopiero w trakcie.
  - **Ważność:** taka zgoda działa raz, nie wygasa po 5 minutach i znika razem z zadaniem albo przy restarcie. Próba nie trafia do rozmowy. W dzienniku są tylko jej odczyty, ze źródłem „plan”, bo naprawdę się odbyły. Gdy próba się nie uda, V zapyta przy starcie zadania.
  - **Koszt:** drugie przejście modelu, kilka sekund. Gdy model pracuje nad innym zadaniem, próba czeka na jego wolną chwilę.
- **Kształt wyniku:** ustalone są cztery. Moduł głównie wykonuje zadania, więc przed zadaniem pokazuje plan do zatwierdzenia, w trakcie listę kroków, a na końcu tekst albo listę. **Propozycja:** oznaczenie trafia do metadanych wyniku (`projectv/view`), tak jak dane do cofnięcia. Brak lub nieznana wartość oznacza tekst, więc moduły z etapu 1 działają bez zmian.

## 9. Struktura repozytorium

Przyjęta ([decyzja 0016](decyzje/0016-struktura-repozytorium.md)). Jedno repozytorium, a w nim każdy moduł w swoim katalogu.

```text
Project-V/
├── README.md                     krótki opis i uruchomienie
├── ProjectV.sln                  wszystkie projekty dla Visual Studio
├── global.json                   wersja .NET SDK, taka sama lokalnie i na GitHubie
├── Directory.Build.props         wspólne ustawienia kompilacji
├── Directory.Packages.props      wersje bibliotek w jednym miejscu
├── Directory.Module.props        wspólne ustawienia modułów
├── docker-compose.yml            rdzeń, opcjonalna Ollama i profil home (etap 5)
├── .env.example                  wzór ustawień, bez haseł
├── .claude/skills/               zasady pracy dla Claude Code
├── .github/workflows/            testy przy każdym pull requeście
├── docs/                         dokumentacja i decyzje
├── src/
│   ├── ProjectV.Core/            rdzeń, działa w Dockerze
│   │   ├── Chat/                 rozmowa i model
│   │   ├── Guard/                poziomy ryzyka i zgody
│   │   ├── Journal/              dziennik działań i dziennik cofania
│   │   ├── Modules/              rejestr modułów i węzłów
│   │   ├── Storage/              baza SQLite
│   │   └── Dockerfile
│   ├── ProjectV.Node/            węzeł, program w Windows
│   ├── ProjectV.ModuleHost/      uruchamianie modułów, wspólne dla rdzenia i węzła
│   ├── ProjectV.ModuleSdk/       jedyna biblioteka, której potrzebuje moduł
│   └── ProjectV.Contracts/       format module.json i wiadomości między rdzeniem a węzłem
├── modules/
│   ├── _template/                wzór nowego modułu, jego dokumentu i zapytania Bruno
│   ├── apps/
│   │   ├── module.json           kontrakt
│   │   ├── src/                  kod
│   │   └── tests/                testy modułu
│   └── system/
├── tests/
│   ├── ProjectV.Core.Tests/
│   ├── ProjectV.Node.Tests/
│   ├── ProjectV.ContractTests/   wspólne testy, które przechodzi każdy moduł
│   ├── sample-modules/sample/    moduł próbny do testów
│   ├── bruno/                    testy endpointów, kolekcja Bruno
│   │   ├── core/                 zapytania do rdzenia i modułu próbnego
│   │   ├── modules/<nazwa>/      zapytania do narzędzi modułu
│   │   └── environments/         adresy, bez tokenów
│   └── commands/                 polskie polecenia do sprawdzania modelu
├── simulated-home/               opis symulowanego domu dla Home Assistant (etap 5)
└── scripts/
    ├── new-module.ps1            tworzy szkielet modułu
    ├── home.ps1                  stawia symulowany dom i przywraca jego stan początkowy (etap 5)
    ├── install.ps1               instaluje i aktualizuje V, który startuje razem z Windows
    └── dev.ps1                   do pracy nad kodem: uruchamia rdzeń i węzeł z repozytorium
```

**Propozycja, etap 2.** Dochodzą trzy katalogi:

- `src/ProjectV.Desktop/`: program w Windows ze skrótem, zasobnikiem, powiadomieniami i oknem. Działa osobno od węzła i rozmawia tylko z rdzeniem, więc błąd interfejsu nie zatrzyma węzła ani modułów.
- `src/ProjectV.Web/`: strony i `tokens.css`, wspólne dla programu w Windows i innych urządzeń w przyszłości. Zwykłe HTML, CSS i JavaScript, bez frameworka i kroku budowania.
- `src/ProjectV.Client/`: mała biblioteka z obsługą rozmowy, wspólna dla konsoli i okna.

**Etap 4** ([0040](decyzje/0040-plan-etapu-4.md)) dodaje `src/ProjectV.Voice/`: mikrofon, mowę na tekst i głos V. Opisuje go plik [Głos](glos.md).

Kod próby leży w `trials/quick-bar/`, poza `ProjectV.sln`, i znika po zadaniu 2.2.

### Kto od kogo zależy

Podgląd: [zaleznosci.svg](diagramy/zaleznosci.svg)

```plantuml
@startuml zaleznosci
!pragma layout smetana
skinparam componentStyle rectangle
skinparam shadowing false
title Zależności między projektami
[modules/*] as MOD
[ModuleSdk] as SDK
[Core] as CORE
[Node] as NODE
[ModuleHost] as HOST
[Contracts] as CON
MOD --> SDK
SDK --> CON
CORE --> HOST
NODE --> HOST
HOST --> CON
@enduml
```

Moduł widzi tylko `ModuleSdk`. Rdzeń i węzeł nie mają odwołania do żadnego modułu, a moduły do siebie nawzajem. Pilnuje tego test w `ProjectV.ContractTests`, więc złamanie zasady zatrzyma pull request.

### Zasady

- **Gdzie szukać:** to, co V potrafi, jest w `modules/`, a to, jak działa, w `src/`.
- **Nowy moduł:** `scripts/new-module.ps1` przyjmuje nazwę, opis i `-RunsOn`. Istniejący dokument modułu zostawia bez zmian, bo zwykle powstaje on wcześniej, przy planowaniu. Skrypt tworzy katalog modułu, dokument w `docs/umiejetnosci/` i zapytania w `tests/bruno/modules/`, a projekty dopisuje do `ProjectV.sln`. To jedyny wspólny plik, który zmienia gałąź modułu.
- **Codzienne używanie:** `scripts/install.ps1`, opisany w części „Instalacja i start z Windows”.
- **Praca nad kodem:** `scripts/dev.ps1` uruchamia rdzeń i węzeł, a z opcją `-Sample` także moduł próbny.
- **Nazwy:** kod i nazwy plików z kodem po angielsku, dokumentacja po polsku. Katalog modułu, pole `name` i początek nazw narzędzi są takie same, np. `apps` i `apps_open`.
- **Katalog `.claude/`** zawiera tylko skille i ustawienia Claude Code. Kopie robocze projektu leżą poza nim.
- **`.gitignore`** obejmuje wyniki kompilacji, także `artifacts/`, `.env`, `*.local.json`, lokalne bazy i dzienniki. Sprawdzamy go w każdym zadaniu. Baza i dzienniki leżą w wolumenie Dockera, poza repozytorium.

### Zmiany względem obecnego kodu

`src/ProjectV` zmienia nazwę na `src/ProjectV.Core`. Otwieranie programów z prototypu trafia do `modules/apps`, a istniejąca kolekcja Bruno z `tests/ProjectV.Tests/project-v-collection` do `tests/bruno`. Zrobi to zadanie 1.1 i kolejne z [planu](plan.md).
