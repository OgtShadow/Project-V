# Plan

**Ustalone:** nie wykonujemy pracy, która nie została najpierw zaplanowana. Zadanie wolno zacząć, gdy jest w tym pliku, ma kryteria ukończenia i zgodę użytkownika. Praca odkryta po drodze najpierw trafia tutaj.

**Ustalone:** najpierw powstaje system modułów, a zakres obejmuje wszystkie umiejętności poza telefonem. Plany etapów 1 i 2 są przyjęte ([0015](decyzje/0015-architektura-i-plan-etapu-1.md), [0033](decyzje/0033-plan-etapu-2.md)). **Propozycja:** podział i kolejność dalszych etapów.

## Lista zadań

| Umiejętność | Moduł | Etap | Stan |
|---|---|---|---|
| System modułów | rdzeń | 1 | na `main` |
| Programy | `apps` | 1 | na `main` |
| System | `system` | 1, odczyt; 3, reszta | odczyt na `main` |
| Pliki | `files` | 2 | zaplanowane |
| Przypomnienia | `reminders` | 2 | zaplanowane |
| Muzyka i dźwięk | `media` | 2 | zaplanowane |
| Pogoda | `weather` | 2 | zaplanowane |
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
| 1.7 | Porównanie modeli i próba całości na Windowsie, 30 poleceń po polsku | `core/stage-1-check` | wyniki dwóch modeli z [architektury](architektura.md#wybór-modelu) zapisane, model wybrany |

**Do zestawu w zadaniu 1.7.** Próby z prawdziwym modelem pokazały pięć błędów, które zestaw ma wychwytywać:

| Błąd | Po poprawce instrukcji |
|---|---|
| model zapowiada sprawdzenie, ale nie używa narzędzia (2 z 11 prób) | 10 z 10 prób poprawnych; w pełnym zestawie 2 błędy w 150 próbach Qwena |
| po odmowie jeszcze raz prosi o zgodę własnymi słowami | 5 z 5 prób poprawnych |
| zwraca się „Pan”, choć nie zna płci użytkownika | 1 błąd w 150 próbach Qwena |
| odpowiada z pamięci rozmowy zamiast sprawdzić: Notatnik zamknięto ręcznie, a V twierdził, że już działa | powtórzone „otwórz notatnik”: przed poprawką 1 z 10, po niej 10 z 10 |
| zapętla się: raz pisał przez 3 min 10 s, ponad 7400 tokenów, a V w tym czasie nie odpowiadał na nic innego | limit długości odpowiedzi; w pomiarze ani razu nie był potrzebny, więc sprawdza go tylko test w kodzie |

Zestaw miał w zadaniu 1.7 30 poleceń, a 5 z nich jest odłożonych i nie służy do poprawiania instrukcji. Każde polecenie powtarzamy co najmniej 5 razy dla każdego modelu.

**Poprawki po etapie 1.** Pierwszą zgłosił użytkownik podczas prób, a drugą pokazał pomiar.

**Nieaktualny stan** (gałąź `core/fresh-state`). Instrukcje modelu mówią, że stan komputera może zmienić się poza rozmową, więc każda prośba o otwarcie, zamknięcie lub sprawdzenie wymaga nowego użycia narzędzia. Zestaw rośnie do 34 poleceń: cztery nowe powtarzają wcześniejszą prośbę. Gotowe, gdy nowe polecenia przechodzą na Gemmie 4 12B, a wynik starych się nie pogorszył. **Propozycja**, jeśli sama instrukcja nie wystarczy: rdzeń oznacza starsze wyniki narzędzi w rozmowie jako nieaktualne.

**Limit odpowiedzi** (gałąź `core/answer-limit`, na podstawie poprzedniej). Jedna odpowiedź modelu ma najwyżej 1024 tokeny. Po jej przekroczeniu V mówi, że przerwał, bo odpowiedź była za długa. Gotowe, gdy test przechodzi, a pełny zestaw poleceń nie wypada gorzej na Gemmie.

**Stan obu poprawek:** gotowe, czekają na zgodę na scalenie. Gemma 4 12B: nowe polecenia 40 z 40, pełny zestaw 170 ze 170.

**Sprawdzian etapu:** zadanie 1.6. Jeśli dodanie drugiego modułu wymaga zmiany w rdzeniu, fundament nie jest gotowy.

**Stan na 2027-01-01:** plan i struktura są przyjęte ([0015](decyzje/0015-architektura-i-plan-etapu-1.md), [0016](decyzje/0016-struktura-repozytorium.md)), a użytkownik dał zgodę na start.

| Zadanie | Stan | Próba na docelowym komputerze |
|---|---|---|
| 1.1 | na `main` | 34 testy przeszły |
| 1.2 | na `main` | 53 testy przeszły |
| 1.3 | na `main` | 62 testy i 37 zapytań Bruno przeszły; węzeł wrócił około sekundy po restarcie rdzenia |
| 1.4 | na `main` | 68 testów i 46 zapytań Bruno przeszło, w tym 2 z prawdziwym modelem |
| 1.5 | na `main` | 18 testów i 7 zapytań Bruno przeszło. „Otwórz Spotify” zadziałało dwa razy (4,3 s i 2,4 s), a „cofnij” od razu je zamknęło. Poprawiono podwójne otwarcie i rozpoznawanie zminimalizowanych programów ze Sklepu; próba Spotify odbyła się tuż przed tą drugą poprawką |
| 1.6 | na `main` | testy i 3 zapytania Bruno przeszły, a narzędzia podają prawdziwe wartości; moduł nie zmienił żadnego pliku rdzenia |
| 1.7 | na `main`, model wybrany | [Gemma 12B 150 ze 150, Qwen 147 ze 150](architektura.md#wybór-modelu). Lżejsza Gemma 4 E4B: 139 ze 150. Wybrana Gemma 12B ([0034](decyzje/0034-gemma-4-12b.md)). Bielik pominięty ([0026](decyzje/0026-bez-bielika.md)) |

**Etap 1 jest zamknięty 2027-01-01.** Cały kod jest na `main`, a testy na GitHubie przechodzą na Linuksie i Windowsie. Wersję .NET SDK przypina `global.json`. Dwa testy portów działają tylko na Linuksie.

## Etap 2. Codzienny pomocnik
**Ustalone:** budowa interfejsu zaczyna się po całym etapie 1 ([0022](decyzje/0022-okno-po-etapie-1.md)).

V działa w tle. Otwiera się szybkim paskiem, a pełne okno ma kafelki i jeden ciągły czat ([0023](decyzje/0023-szybki-pasek-i-kafelki.md), [0025](decyzje/0025-pasek-tylko-do-pisania.md), [0024](decyzje/0024-interfejs-webowy.md), [0020](decyzje/0020-ciemny-wyglad.md)). Szczegóły opisuje [interfejs](interfejs.md). Dochodzą moduły plików, przypomnień, muzyki i pogody, szybka ścieżka bez modelu oraz rozszerzony zestaw testowych poleceń po polsku.
- **Gotowe, gdy:** porządkowanie folderu pokazuje plan przed zmianą, „cofnij” przywraca pliki, przypomnienie przeżywa restart komputera, a model trafia we właściwe narzędzie w co najmniej 90% poleceń testowych (próg do ustalenia po pierwszym pomiarze).

**Ustalone:** front korzysta wyłącznie z tokenów opisanych w [konwencji stylu](styl.md) ([0032](decyzje/0032-front-na-tokenach.md)). Dotyczy to każdego zadania 2.2–2.9. Plik `tokens.css` i jego miejsce w repozytorium ustala zadanie 2.1, a w 2.2 powstaje automatyczny test, który odrzuca wartości wpisane poza nim.

**Praca pod nieobecność użytkownika** (od 2027-01-01). Użytkownik zlecił start etapu 2, gdy tylko scalenie etapu 1 i testy przejdą, z testowaniem i bez zbędnych pytań. Dlatego:

- Gdy czegoś nie ustalono, obowiązuje **Propozycja** z dokumentacji, a gdy jej nie ma, najprostsze rozwiązanie, które da się cofnąć. Taki wybór trafia do listy niżej.
- Zadania powstają na swoich gałęziach. Etap 2 trafia na `main` dopiero po zgodzie użytkownika.
- Testy porządkowania plików działają tylko na folderach próbnych, nigdy na prawdziwych Pobranych ani OneDrive.
- Zadanie, które wymaga oka użytkownika, dostaje stan „do obejrzenia”, a praca idzie dalej.

**Na powrót użytkownika:**

- 2.1: nacisnąć prawdziwy skrót i sprawdzić pasek nad innymi programami i grą.
- 2.2: obejrzeć działający pył i go przyjąć.
- Zgoda na scalenie poprawek `core/fresh-state` i `core/answer-limit`.
- Zgoda na scalenie gotowych zadań etapu 2.

**Wybory podjęte bez użytkownika**, do potwierdzenia lub zmiany. Opisują je [architektura](architektura.md) i [interfejs](interfejs.md):

- Cisza obejmuje każdy pełny ekran, więc także film, a nie tylko grę.
- Modułu nie da się jeszcze wyłączyć z okna.
- Kafelki w „Dzisiaj” stoją jeden pod drugim, a wybór połowy szerokości czeka na rutyny w etapie 3.
- Działu „Rutyny” nie ma do etapu 3, a Ustawienia to jedna strona bez podstron.
- Bez modelu działają też gotowe zdania modułów, np. „ciszej”. Zdania z dowolną nazwą, np. „zamknij …”, działają tak tylko wtedy, gdy model nie odpowiada.
- Przy braku rdzenia okno proponuje uruchomienie Docker Desktop, a przy braku modelu Ollamy.
- Pogoda pamięta pierwszą podaną miejscowość i zmienia ją tylko na prośbę.

**Zadania interfejsu** (ustalone 2027-01-01):

| Nr | Zadanie | Gotowe, gdy |
|---|---|---|
| 2.1 | Próba techniczna | pasek z WebView2 otwiera się skrótem w mniej niż 0,3 s, także po dłuższej przerwie, przezroczysta, rozmyta krawędź nad innym programem działa płynnie, a zużycie pamięci jest zmierzone |
| 2.2 | Szybki pasek i zasobnik | polecenie z etapu 1 wpisane w pasku działa jak w konsoli, wynik przychodzi w powiadomieniu, logo otwiera okno, a schowanie paska niczego nie przerywa. Użytkownik obejrzał działający pył i go przyjął |
| 2.3 | Okno z czatem | ciągła rozmowa, wyszukiwanie, komendy i streszczanie działają, polecenia z paska trafiają do tej samej rozmowy, a rozmiary kafelków zostają po ponownym uruchomieniu. **Propozycja:** „Zatrzymaj” przerywa też zwykłą odpowiedź, nie tylko zadanie z krokami |
| 2.4 | Kafelek z krokami | postęp widać na żywo, a zadanie da się zatrzymać i cofnąć |
| 2.5 | Pytanie o zgodę i cofanie | trzy odpowiedzi działają w oknie i w powiadomieniu, schowanie okna nie gubi pytania, a „Cofnij” odwraca działanie |
| 2.6 | Działy: Dzisiaj, Dziennik, Ustawienia z modułami i zgodami | każdą zgodę da się odwołać, „Zwolnij kartę” usuwa model z pamięci karty, a nowy moduł pojawia się bez zmian w kodzie okna |
| 2.7 | Żywe tło, cisza w grze i awarie | w pełnym ekranie przechodzą tylko pytania o zgodę, brak modelu i rdzenia mają własny komunikat, a okno samo wraca po odzyskaniu połączenia |
| 2.8 | Kolejka poleceń w rdzeniu i w oknie, po 2.4 | dwa zadania zlecone z paska wykonują się po kolei, a kolejkę da się zmienić, wstrzymać i wznowić, także po restarcie |
| 2.9 | Wygoda pisania, po 2.3 | szkic, historia i podpowiadanie końcówki działają w pasku i w czacie bez modelu |

**Stan:** wszystkie zadania etapu 2 są napisane i przechodzą testy w chmurze.

- **Sprawdzone na docelowym komputerze:** 2.1 ([pomiary](architektura.md#próba-szybkiego-paska)) i 2.2, oba do obejrzenia przez użytkownika, oraz 2.3, 2.4, 2.5 i 2.10–2.13. Próby 2.3–2.5 i 2.10–2.12 szły też z prawdziwym modelem, a ostatni pełny zestaw dał 167 ze 168.
- **Czeka na próbę, w tej kolejności:** 2.8, poprawka pętli po odmowie (gałąź `core/answer-retry`), 2.9, 2.6, 2.7, 2.14 i 2.15.
- **Nie sprawdzono:** uruchamiania Spotify od zera w module `media`.

**Zadania modułów** (ustalone 2027-01-01, zakres według [0028](decyzje/0028-moduly-etapu-2.md)). Nie zależą od interfejsu, więc mogą powstawać równolegle z nim. Narzędzia i błędy każdego modułu opisze jego plik w `umiejetnosci/`, zanim powstanie kod.

| Nr | Moduł | Zakres | Gotowe, gdy |
|---|---|---|---|
| 2.10 | `files`, w Windows | szukanie, lista, plan porządków i przenoszenie w Pobranych i OneDrive. Patrzy na nazwy i daty, nie czyta treści | plan widać przed zmianą, „cofnij” przywraca pliki, konflikt nazw niczego nie nadpisuje, a repozytoria i pliki dostępne tylko w chmurze są pomijane |
| 2.11 | `reminders`, w rdzeniu | dodanie, lista, zmiana i usunięcie; terminy jednorazowe i powtarzane | przypomnienie przeżywa restart komputera, a spóźnione pojawia się po starcie z informacją o spóźnieniu |
| 2.12 | `media`, w Windows | odtwarzanie, pauza, następny utwór, głośność; sterowanie przez [sesje multimedialne Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager), bez konta i internetu | polecenia działają na Spotify, a „cofnij” przywraca głośność. Wybór konkretnej playlisty wymaga logowania do Spotify i zostaje na później |
| 2.13 | `weather`, w kontenerze | pogoda teraz i prognoza dla podanej miejscowości z [Open-Meteo](https://open-meteo.com/en/terms), bez klucza i niekomercyjnie | wysyła tylko miejscowość, powtórne pytanie w ciągu 30 minut nie łączy się z siecią, a brak internetu daje jasny komunikat |

**Zadania wspólne.** Były w zakresie etapu, a teraz mają numery:

| Nr | Zadanie | Gotowe, gdy |
|---|---|---|
| 2.14 | Trudniejszy zestaw poleceń, także z kilkoma krokami | zestaw obejmuje nowe moduły, wychwytuje puste odpowiedzi, surowe dane narzędzi i zmyślone stwierdzenia, a wybrany model jest na nim zmierzony |
| 2.15 | Szybka ścieżka bez modelu | najczęstsze polecenia, np. „pauza”, działają przy wyłączonym modelu |

**Kolejność (Propozycja).** Dwa tory, na przemian:

- Interfejs: 2.1, 2.2, 2.3, 2.5, 2.4, 2.8, 2.9, 2.6, 2.7. Próba techniczna jest pierwsza, bo może zmienić sposób budowy paska.
- Moduły: 2.11, 2.12, 2.10, 2.13. Przypomnienia najwcześniej sprawdzą powiadomienia, a pliki wchodzą po prostszych modułach, bo mogą najwięcej zepsuć.
- Na końcu 2.14 i 2.15, gdy znane są wszystkie narzędzia.

## Etap 3. Pamięć i inicjatywa
Pamięć, rutyny i tryby, zadania cykliczne, podpowiedzi, Discord i pozostałe funkcje modułu `system`. Tryb pracy i tryb gry ([0030](decyzje/0030-tryb-pracy-i-gry.md)) działają tu bez świateł, które dojdą w etapie 5.
- **Gotowe, gdy:** wszystko, co V pamięta, można zobaczyć i usunąć, a rutyna działa przy wyłączonym modelu.

## Etap 4. Głos po polsku
Najpierw mówienie po wciśnięciu skrótu, potem budzenie zwrotem, np. „hej V” ([0031](decyzje/0031-budzenie-zwrotem.md)). Przed etapem potrzebna jest próba zwrotów na głosie użytkownika.
- **Gotowe, gdy:** te same polecenia testowe wypowiedziane na głos działają, a działania nieodwracalnego nie da się zatwierdzić przypadkowym „tak”.

## Etap 5. Dom
Połączenie z Home Assistant. Sam Home Assistant działa na osobnym, stale włączonym urządzeniu.
- **Gotowe, gdy:** V steruje wybranymi urządzeniami, a automatyzacje domowe działają także przy wyłączonym komputerze.

## Etap 6. Rozszerzenia
Dokumenty i ekran. Kolejność wybierzemy na podstawie tego, czego zabraknie w codziennym użyciu.

## Warunek dla modułów czytających obcą treść

Pierwszy moduł, który czyta treść dokumentów lub stron, musi przynieść ze sobą regułę „obca treść a stałe zgody” z [architektury](architektura.md). Według obecnego planu będzie to `documents` albo `screen` w etapie 6. Warunek dotyczy też wcześniej: modułu `files`, jeśli zacznie czytać zawartość plików, i pierwszego modułu, który wysyła coś w imieniu użytkownika, np. `discord` w etapie 3. Same nazwy plików mogą zawierać ukryte polecenie, a taki moduł pozwoliłby wynieść dane.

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
