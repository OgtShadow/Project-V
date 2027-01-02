# Plan

**Ustalone:** nie wykonujemy pracy, która nie została najpierw zaplanowana. Zadanie wolno zacząć, gdy jest w tym pliku, ma kryteria ukończenia i zgodę użytkownika. Praca odkryta po drodze najpierw trafia tutaj.

**Ustalone:** najpierw powstaje system modułów, a zakres obejmuje wszystkie umiejętności, z telefonem na później. Plany etapów 1–5 są przyjęte ([0015](decyzje/0015-architektura-i-plan-etapu-1.md), [0033](decyzje/0033-plan-etapu-2.md), [0035](decyzje/0035-plan-etapu-3.md), [0040](decyzje/0040-plan-etapu-4.md), [0038](decyzje/0038-plan-symulowanego-domu.md)). **Propozycja:** podział i kolejność dalszych etapów.

## Lista zadań

| Umiejętność | Moduł | Etap | Stan |
|---|---|---|---|
| System modułów | rdzeń | 1 | na `main` |
| Programy | `apps` | 1 | na `main` |
| System | `system` | 1, odczyt; 3, reszta | odczyt na `main` |
| Pliki | `files` | 2 | na `main` |
| Przypomnienia | `reminders` | 2 | na `main` |
| Muzyka i dźwięk | `media` | 2 | na `main` |
| Pogoda | `weather` | 2 | na `main` |
| Pamięć | `memory` | 3 | zaplanowane |
| Rutyny i tryby | rdzeń | 3 | zaplanowane |
| Discord | `discord` | 3 | zaplanowane |
| Głos | klient głosowy | 4 | zaplanowane |
| Dom | `home` | 5 | do zaplanowania |
| Moje dokumenty | `documents` | 6 | do zaplanowania |
| Ekran | `screen` | 6 | do zaplanowania |
| Telefon | połączenie z V, także z własnym launcherem | na później | [pomysł](dostep.md) |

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

**Stan obu poprawek:** na `main`. Gemma 4 12B: nowe polecenia 40 z 40, pełny zestaw 170 ze 170.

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
- Obejrzeć okno i powiadomienia.
- Instalacja od zera.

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
| 2.16 | Przesuwanie paska za logo, zlecone 2027-01-02 | pasek daje się przeciągnąć po ekranie, wraca w to samo miejsce po ponownym uruchomieniu, nie wychodzi poza ekran, a kliknięcie logo nadal otwiera okno. Gałąź `core/bar-move` |

**Stan na 2027-01-02:** zadania 2.1–2.15 i poprawki po etapie 1 są na `main`, scalone za zgodą użytkownika, a V na docelowym komputerze jest zaktualizowany. Do zamknięcia etapu brakuje obejrzenia paska, okna i powiadomień przez użytkownika oraz potwierdzenia wyborów podjętych bez niego.

| Co | Wynik |
|---|---|
| Testy w kodzie i na GitHubie | przechodzą |
| Bruno | wszystkie zapytania dobre: rdzeń 74, pliki 4, przypomnienia 9, pogoda 3 |
| Zestaw poleceń z 2.14, Gemma 4 12B | 393 z 400 (80 poleceń po 5 razy), mediana 0,8 s, najdłużej 4,5 s. Wszystkie 7 błędów uznano za pomyłki samego zestawu, a po jego poprawieniu te polecenia dały 39 z 40 |
| Gotowe zdania bez modelu z 2.15 | od 18 do 350 ms |
| Przypomnienia, rdzeń w Dockerze | godzina taka jak w Windows, powiadomienie 0,5 s po terminie |
| Pasek na ekranie ze skalą 150% | ostry i dobrze ustawiony |
| Użycie karty przez otwarte okno | 0,4–0,5% w spoczynku, 24%, gdy V pracuje |
| Ponowna prośba po odmowie | V znów pyta o zgodę: 54 z 54, przed poprawką 49 z 54 |

**Znane słabości:** drugie z rzędu „zamknij spotify” mniej więcej raz na 20 kończy się słowami „już zamknięte” bez sprawdzenia. Gdy model nie działa, a do nazwy pasuje kilka programów, „otwórz painta” się nie udaje, a „zamknij painta” pyta o zgodę, zanim okaże się, że V nie wie, który zamknąć.

**Nie sprawdzono:**

- instalacji od zera;
- powiadomień na ekranie w skali innej niż 100%, bo zawsze pokazują się na głównym;
- przycisków, które uruchamiają Ollamę i Docker Desktop;
- uruchamiania Spotify od zera.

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

**Ustalone** 2027-01-02 ([0035](decyzje/0035-plan-etapu-3.md)). Zawartość trybów opisuje decyzja [0030](decyzje/0030-tryb-pracy-i-gry.md). Scalenie z `main` wymaga zgody użytkownika.

**Stan:** 3.11 jest na `main`. 3.1 i 3.2 mają kod, testy, opis i próbę w Windows. 3.3 ma kod, testy i opis na gałęzi `core/routines`, a próba z prawdziwym modelem dała 274 z 276. 3.4 ma kod, testy i opis na gałęzi `core/routines-window`, działa w prawdziwym oknie. 3.5 ma kod, testy i opis na gałęzi `core/card-hold`, a „zwolnij kartę aż do…” działa w Windows z kalkulatorem. Czeka na próbę z prawdziwymi grami. 3.6 ma kod, testy i opis na gałęzi `core/routine-clock` i działa w Windows. 3.7 ma kod, testy i opis na gałęziach `core/notice-until` i `modul/system-power`, a 3.8 na `core/hints` i `modul/hints`. Oba działają w Windows, ale w 3.7 nie sprawdzono prawdziwego uśpienia, wyłączenia i blokady. 3.12 ma kod, testy i opis na gałęzi `core/card-lean`, która zawiera wszystkie wcześniejsze, a pomiar wariantów oszczędnych trwa. 3.9 i 3.9a mają kod, testy i [opis](umiejetnosci/discord.md) na gałęziach `modul/discord` i `modul/discord-stream`. Logowanie do prawdziwego Discorda działa: właściciel aplikacji ma dostęp bez listy testerów, a Discord przyznał też uprawnienia do streamu i kamery. Kanały, dźwięk, stream i kamera czekają na próbę z udziałem użytkownika. 3.13 ma kod, testy i opis na gałęzi `core/backup` i czeka na próbę w Windows.

V zaczyna pamiętać, zna zestawy czynności i sam się odzywa, gdy ma to sens. Tryby działają tu bez świateł, które dojdą w etapie 5.

- **Gotowe, gdy:** wszystko, co V pamięta, można zobaczyć i usunąć, a rutyna działa przy wyłączonym modelu.

| Nr | Zadanie | Zakres | Gotowe, gdy |
|---|---|---|---|
| 3.1 | Obca treść a stałe zgody, rdzeń | moduł oznacza w `module.json` narzędzie, które czyta cudzy tekst. Po jego użyciu stałe zgody na pojedyncze narzędzia nie działają do końca polecenia, a z cudzego tekstu nic nie trafia do pamięci bez pytania | na module próbnym ukryte polecenie w tekście kończy się pytaniem, a rutyny i nazwy plików działają bez dodatkowych pytań |
| 3.2 | Moduł `memory`, w rdzeniu | „zapamiętaj”, „co o mnie wiesz”, „zapomnij”. Krótkie fakty V ma zawsze pod ręką, resztę wyszukuje | V pamięta fakt po `/nowy` i po restarcie, każdy wpis widać i da się usunąć w oknie, a „cofnij” działa na zapis i usunięcie |
| 3.3 | Rutyny, rdzeń | lista kroków z narzędzi różnych modułów, własne zdania i jedna stała zgoda na całość. Powstaje z ułożonej listy albo z ostatniego polecenia: „zapisz to jako rutynę”. Krok może mieć znacznik „zawsze pytaj”, np. uśpienie w „wychodzę” | rutyna działa bez modelu, „cofnij” odwraca całość poza tym, czego się nie da, a zmiana kroków wymaga nowej zgody. Krok ze znacznikiem pyta mimo zgody na całość |
| 3.4 | Dział „Rutyny” w oknie | lista, edycja, pominięcie kroku, przyciski w „Dzisiaj”, wybór połowy szerokości kafelka, a także wyłączanie modułów w Ustawieniach | rutynę da się ułożyć, zmienić i usunąć bez pisania, a wyłączony moduł znika z narzędzi modelu |
| 3.5 | Tryb pracy, koniec pracy i tryb gry | praca: Docker, VS Code, Spotify, Claude. Koniec pracy: zamyka tylko VS Code ([0037](decyzje/0037-rutyna-koniec-pracy.md)). Gra: podana gra, Spotify, Discord i zwolnienie karty. Osobne polecenie „zwolnij kartę aż do…”, np. do zamknięcia podanej aplikacji | wszystkie działają zdaniem i przyciskiem, koniec pracy nie gubi niezapisanych zmian, już otwarte programy nie uruchamiają się drugi raz, a bez nazwy gry V o nią pyta. Zwolniona karta pozostaje wolna do spełnienia warunku, także przy kolejce, a V mówi, do kiedy |
| 3.6 | Zadania cykliczne, rdzeń | uruchamianie rutyn o wybranej porze, np. „w dni robocze o 8 tryb pracy”. Tylko rutyny, bo mają stałe kroki | rutyna rusza o czasie także bez modelu. Spóźniona o ponad godzinę nie rusza sama, tylko pyta. Bez stałej zgody V pyta, a nie wykonuje |
| 3.7 | Reszta modułu `system` | co obciąża komputer, blokada ekranu, uśpienie, wyłączenie i ponowne uruchomienie | wyłączenie ma 60 sekund na rozmyślenie się, a uśpienie nie gubi kolejki i przypomnień |
| 3.8 | Podpowiedzi | mało miejsca na dysku, stare instalatory w Pobranych i powtarzany zestaw czynności, z którego V proponuje rutynę. Układa je kod, nie model | najwyżej jedna naraz, nigdy w pełnym ekranie, „Nie teraz” ucisza temat na tydzień, a całość można wyłączyć |
| 3.9 | Moduł `discord`, w Windows: część podstawowa | próba techniczna, potem: dołącz do kanału głosowego, rozłącz, wycisz mikrofon, wycisz dźwięk, głośność. Nie czyta ani nie wysyła wiadomości | V dołącza do kanału z listy użytkownika, a tryb gry może mieć to jako krok |
| 3.9a | Moduł `discord`: stream i kamera ([0042](decyzje/0042-pelna-integracja-discord.md)) | druga próba techniczna, potem udostępnianie okna wybranego programu i kamera. Uprawnienia do nich są osobne, więc odmowa Discorda nie psuje części podstawowej | „pokaż im Factorio” pyta o zgodę i udostępnia tylko okno gry, a „skończ stream” działa od razu |
| 3.10 | Zestaw poleceń dla etapu 3 | pełny pomiar na końcu etapu. Nowe polecenia dochodzą do zestawu przy każdym zadaniu, żeby pogorszenie wyszło od razu | wybrany model jest na nim zmierzony, a stare polecenia nie wypadają gorzej |
| 3.11 | V startuje razem z Windows | węzeł i okno działają w tle po zalogowaniu, bez skryptu i otwartego PowerShella. Programy są zainstalowane w osobnym folderze i mają prostą aktualizację. Ustawienia mają wyłącznik | po restarcie komputera skrót otwiera pasek bez żadnej czynności użytkownika, a gdy Docker jeszcze wstaje, V mówi o tym i sam się łączy. Okno podnosi węzeł po awarii |
| 3.12 | Trzy stany karty ([0039](decyzje/0039-trzy-stany-karty.md)) | najpierw pomiar dwóch wariantów stanu oszczędnego, także podczas gry: Gemma 4 E4B i Gemma 4 12B częściowo w RAM, przy kilku podziałach między kartę i RAM oraz ze skróconym kontekstem. Potem wybór stanu zdaniem, przyciskiem i w rutynie, także „aż do…”, oraz stan zapamiętany dla każdej gry | V dobiera stan do zwykłego zdania, np. „zostaw więcej miejsca dla gry”, i mówi, ile karty zajmuje. Z każdego stanu da się wrócić także bez modelu |
| 3.12a | Model oszczędny podczas rezerwacji karty ([0044](decyzje/0044-pomysly-do-etapow-3-6.md)) | gdy karta ma być wolna dla gry, a polecenie wymaga modelu, V proponuje wczytanie modelu oszczędnego i mówi, ile karty zajmie | po zgodzie V odpowiada modelem oszczędnym, rezerwacja trwa dalej, a po odpowiedzi model znów schodzi z karty |
| 3.13 | Kopia zapasowa V ([0041](decyzje/0041-kopia-i-zaznaczony-tekst.md)) | **Propozycja** szczegółów: raz dziennie pamięć, rutyny, zgody, ustawienia i rozmowa trafiają do wybranego folderu, zostaje 7 ostatnich kopii. Bez tokenów i kluczy dostępu. Przywracanie z Ustawień, także po utracie wolumenu | na próbnym V kopia przywraca pamięć, rutyny i zgody po usunięciu wolumenu, a nieudana kopia jest widoczna, a nie cicha |

**Kolejność:** 3.11, 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 3.8, 3.9, 3.9a, 3.12, 3.12a, 3.10, 3.13. Zadania 3.9a i 3.12 mogą się wyprzedzać, bo nie zależą od siebie. Start z Windows jest pierwszy, bo bez niego przypomnienia i rutyny o stałej porze zależą od ręcznego uruchomienia. Tryby powstają przed Discordem, więc działają, nawet jeśli próba 3.9 się nie uda.

**Ustalenia techniczne** po przejrzeniu kodu:

- **3.11:** węzeł startuje w sesji użytkownika, a nie jako usługa Windows, bo usługa nie otworzy okien. Osobny folder jest potrzebny, bo działający V blokuje pliki, które nadpisuje budowanie. Docker Desktop i Ollama też muszą startować przy logowaniu.
- **3.2:** nowe pole w `module.json`, podobne do `upcoming`. Rdzeń sam woła wskazane narzędzie i dokleja krótkie fakty do rozmowy, a moduł nie ma na nią wpływu.
- **3.3:** zgoda na rutynę to nowy rodzaj zgody, związany z krokami i ich parametrami. Dziś zgoda dotyczy narzędzia.
- **3.5:** blokada modelu obejmuje też kolejkę, bo jej planowanie i wykonanie używają modelu.
- **3.6:** pory pilnuje rdzeń, a nie moduł `reminders`, bo moduł nie uruchamia cudzych narzędzi.

**Na co uważać:**

- **Karta w trybie gry.** Samo zwolnienie nie wystarczy, bo pierwsze zwykłe zdanie załadowałoby model z powrotem i zabrało grze ok. 9,5 GB. Dlatego do słów „koniec grania” V używa tylko gotowych zdań i rutyn, a o resztę pyta, czy załadować model.
- **Warunek zwolnienia karty** (**Propozycja** szczegółów). Warunkiem jest zamknięcie aplikacji, godzina albo czas, np. „na dwie godziny”. Tryb gry używa tego samego mechanizmu i kończy się sam po zamknięciu gry, a „koniec grania” działa zawsze. Model wraca dopiero przy następnym poleceniu, a nie od razu. Programy startowe gier często zamykają się tuż po uruchomieniu gry, więc V musi pilnować samej gry, a nie programu, który ją włączył. Po restarcie komputera warunek znika.
- **Gry do próby w 3.5:** League of Legends (program Riot), Genshin Impact (HoYoverse) i Factorio (Steam). **Propozycja:** każda gra ma w ustawieniach wskazany program, którego V pilnuje. Do sprawdzenia na komputerze:
  - League of Legends: czy między meczami działa tylko klient. Jeśli tak, V pilnuje klienta, bo inaczej karta wracałaby do V po każdym meczu.
  - Genshin Impact: w menu Start na komputerze użytkownika jest tylko program HoYoPlay, więc V nie znajdzie gry po nazwie. **Otwarte:** czy tryb gry ma otwierać HoYoPlay, a pilnować samej gry. Trzeba też sprawdzić, czy start wymaga zgody administratora. Tę zgodę musi wtedy kliknąć użytkownik, a V mówi, że na nią czeka.
  - Zabezpieczenia gier: czy pasek i skrót działają nad grą. Riot pisze, że [zewnętrzne narzędzia czytające pamięć gry nie będą działać](https://www.riotgames.com/en/DevRel/vanguard-faq). V sprawdza więc tylko, czy program działa, i nigdy nie zagląda do pamięci gry ani niczego w niej nie klika.
- **Stany karty.** Model dostaje opis trzech stanów i wie, który jest włączony. W stanie „poza kartą” modelu nie ma, więc powrót działa gotowym zdaniem, przyciskiem albo po pytaniu V, czy go wczytać. Pomiar blokuje Ollamę, więc robimy go, gdy użytkownik nie korzysta z V. Pamięć karty mierzymy przez `nvidia-smi`, bo Ollama 0.40 podaje w `/api/ps` dla Gemmy 4 błędny rozmiar: 1,5 GB zamiast ok. 9,5 GB.
- **Skrócony kontekst w stanie oszczędnym.** Polecenia mają być dobrze rozumiane, a słabiej może działać nawiązywanie do dawnej rozmowy. **Propozycja:** model dostaje narzędzia, krótkie fakty i dwie ostatnie wymiany, bez streszczenia starszej rozmowy. Dwie, bo „zamknij go” i „a teraz głośniej” wymagają poprzedniego zdania. Rozmowa zapisuje się w całości, więc po powrocie do stanu pełnego V znów ją pamięta. Zestaw poleceń musi objąć takie nawiązania.
- **Docker.** Tryb pracy otwiera okno Dockera, ale rdzeń V działa w Dockerze, więc ten krok nie uruchomi V od zera.
- **Discord.** [Sterowanie lokalnym Discordem](https://docs.discord.com/developers/topics/rpc) bez zatwierdzenia aplikacji działa tylko dla kont z listy testerów, a nowym projektom Discord zaleca inne narzędzie. Potrzebna jest więc własna, prywatna aplikacja w panelu Discorda. Plan awaryjny: V tylko otwiera Discorda. Dokumentacja Discorda jest tu niespójna: strona o RPC dopuszcza testerów, a [strona o OAuth2](https://docs.discord.com/developers/topics/oauth2) mówi o zatwierdzonych partnerach. Próba 2027-01-02 pokazała, że dostęp ma właściciel prywatnej aplikacji. Wystarczy Client ID, bo logowanie z PKCE nie wymaga hasła aplikacji.
- **Pamięć** jest zwykłym tekstem w bazie na tym komputerze. Nie nadaje się na hasła.

### Discord: zakres pełnej integracji

Pełna integracja jest ustalona ([0042](decyzje/0042-pelna-integracja-discord.md)). Lista i poziomy zgody to **Propozycja**.

| Funkcja | Oparcie | Zgoda | Zadanie |
|---|---|---|---|
| dołącz, rozłącz, zmień kanał | [oficjalna dokumentacja](https://docs.discord.com/developers/topics/rpc) | nie pyta | 3.9 |
| wycisz i włącz mikrofon, wycisz dźwięk | oficjalna | nie pyta | 3.9 |
| głośność mikrofonu, rozmowy i jednej osoby, np. „ścisz Kubę” | oficjalna | nie pyta | 3.9 |
| tłumienie szumów, wybór mikrofonu i głośników | oficjalna | nie pyta | 3.9 |
| stream okna wybranego programu | [nieoficjalny opis](https://docs.discord.food/topics/rpc), używają go [inne programy](https://github.com/ersinkoc/phonebox/pull/370) | pyta; stała zgoda dotyczy jednego programu na jednym kanale | 3.9a |
| stream całego ekranu | jak wyżej, V otwiera tylko okno wyboru w Discordzie | wybiera użytkownik | 3.9a |
| koniec streamu, wyłączenie kamery | jak wyżej | nie pyta | 3.9a |
| włączenie kamery | jak wyżej | pyta zawsze, bez stałej zgody | 3.9a |
| dźwięki z tablicy kanału | jak wyżej | nie pyta | później |
| czytanie i pisanie wiadomości | wymagałoby bota albo konta użytkownika | nie robimy | |

- **Co widzą inni.** Pytanie przed streamem podaje program, kanał i liczbę osób. V udostępnia jedno okno, a nie ekran, żeby nie pokazać powiadomień ani innych okien. Gdy program ma kilka okien albo V nie umie wskazać właściwego, otwiera wybór w Discordzie.
- **Ryzyko.** Uprawnień do streamu i kamery nie ma w oficjalnej dokumentacji, więc Discord może je odebrać albo zmienić, choć dziś je przyznał. Wtedy V powie, że tego nie potrafi, a reszta działa dalej.
- **Ustawienia głosu.** Według dokumentacji zmienia je naraz tylko jeden program, a po jego rozłączeniu wracają do poprzednich. Wyciszenie może więc zniknąć, gdy V się zamknie. Sprawdzi to próba.

## Etap 4. Głos po polsku

**Ustalone:** najpierw mówienie po wciśnięciu skrótu, potem budzenie zwrotem, np. „hej V” ([0031](decyzje/0031-budzenie-zwrotem.md)). Przed etapem potrzebna jest próba na głosie użytkownika: przy biurku i z drugiego końca pokoju, także przy grającej muzyce.

**Plan przyjęty** 2027-01-02 ([0040](decyzje/0040-plan-etapu-4.md)). Szczegóły są w pliku [Głos](glos.md), a zadania poniżej. Mowa działa na procesorze, więc nie zabiera pamięci karty w żadnym z trzech stanów.

- **Gotowe, gdy:** te same polecenia testowe wypowiedziane na głos działają, a działania nieodwracalnego nie da się zatwierdzić przypadkowym „tak”.

| Nr | Zadanie | Gałąź | Gotowe, gdy |
|---|---|---|---|
| 4.1 | Próba na głosie użytkownika: zwroty, polecenia, głosy V, czas i RAM | `core/voice-trial` | jest tabela wyników wobec progów z [opisu próby](glos.md#próba-przed-etapem), wybrany głos V i sposób wykrywania zwrotu, a nagrania są usunięte |
| 4.2 | Program głosu: mikrofon i mowa na tekst po przytrzymaniu skrótu | `core/voice` | przytrzymanie skrótu wpisuje zdanie do paska, a puszczenie je wysyła. Awaria programu głosu nie zamyka paska, a brak mikrofonu daje jasny komunikat |
| 4.3 | Nazwy, liczby i własne poprawki | `core/voice-names` | „głośność na trzydzieści” i „odpal Genshina” działają głosem bez modelu, a poprawka podana raz działa na stałe |
| 4.4 | V mówi: krótka odpowiedź, przerywanie, przyciszanie muzyki, [wybór urządzenia](glos.md#gdzie-słychać-v) | `core/voice-speech` | na głos V odpowiada głosem, najwyżej dwoma zdaniami, „stop” ucisza go w pół sekundy, a muzyka wraca do poprzedniej głośności. Głos idzie przez bieżące urządzenie Windows, a „odpowiedz mi przez głośniki” zmienia to bez ruszania dźwięku gry |
| 4.5 | Zgoda głosem | `core/voice-consent` | „tak, zamknij” zatwierdza jedno działanie, a samo „tak”, cisza, głos V i odpowiedź po 10 sekundach niczego nie zatwierdzają |
| 4.6 | Budzenie zwrotem w kilku zapisach, [dziennik przebudzeń](glos.md#dziennik-przebudzeń), wyłącznik i znak, że V słucha | `core/wake` | progi z próby są spełnione w codziennym użyciu, słuchanie wyłącza się jednym kliknięciem, dziennik pokazuje czas i odczytane hasło każdego przebudzenia, a wypowiedzi bez zwrotu nie zostawiają śladu na dysku |
| 4.7 | Zestaw poleceń głosem, także przy grze i w trzech stanach karty | `core/stage-4-check` | różnica wobec tych samych poleceń pisanych jest znana, a gra nie przycina wyraźnie bardziej niż bez głosu |
| 4.8 | Dyktowanie do dowolnego programu | `core/dictation` | osobny skrót wpisuje powiedziany tekst w miejscu kursora, także w edytorze i przeglądarce, niczego nie wysyła i nie naciska `Enter` |
| 4.9 | Wyciszanie Discorda, gdy użytkownik mówi do V, po 3.9 | `core/voice-discord` | przy skrócie znajomi nie słyszą polecenia, a mikrofon wraca do stanu sprzed polecenia, także po awarii programu głosu |
| 4.10 | Rutyna „Dzień dobry”, po 4.4 ([0044](decyzje/0044-pomysly-do-etapow-3-6.md)) | `core/spoken-routines` | użytkownik wybiera, układa i wyłącza to, co V opowiada, np. pogodę, przypomnienia i stan komputera, oraz dopisuje własne zdania. Działa bez modelu, głosem i tekstem |

**Kolejność:** 4.1–4.6, 4.8, 4.9, 4.10 i na końcu pomiar 4.7. Przy budzeniu zwrotem znajomi usłyszą samo „hej V”, bo wyciszyć można dopiero po jego rozpoznaniu. 4.1 może ruszyć przed końcem etapu 3, bo nie zależy od jego kodu. Gdy zwrot nie przejdzie próby, pozostałe zadania robimy bez 4.6.

## Etap 5. Dom

**Ustalone** 2027-01-02 ([0036](decyzje/0036-symulowany-dom.md), [0038](decyzje/0038-plan-symulowanego-domu.md)). Pokoje, urządzenia i sposób budowy opisuje [symulowany dom](symulowany-dom.md), a narzędzia [moduł `home`](umiejetnosci/home.md).

**Stan:** użytkownik zlecił 2027-01-02 przygotowanie symulowanego domu przed etapem, więc zadania 5.1 i 5.2 ruszyły wcześniej. 5.2 jest gotowe: dom działa w Docker Desktop na komputerze użytkownika, a wszystkie urządzenia przeszły sprawdzenie. Kod na gałęzi `core/simulated-home` czeka na zgodę na scalenie z `main`. Pozostałe zadania czekają na swoją kolej.

Wyniki 5.1: konto bez uprawnień administratora steruje urządzeniami i czyta pokoje oraz etykiety, stan wraca po restarcie, a Home Assistant zajmuje na komputerze użytkownika 336 MB RAM. Zostaje jedno: lampę zapalił tokenem skrypt i osobny kontener, a nie rdzeń, bo moduł `home` jeszcze nie istnieje. Z sieci rdzenia sprawdzono tylko, że adres `http://homeassistant:8123` odpowiada. Resztę potwierdzi zadanie 5.3.

Home Assistant działa naprawdę, a zmyślone są tylko urządzenia, więc po zakupach wymieniamy urządzenia i adres, a moduł zostaje. Automatyzacje działające przy wyłączonym komputerze wymagają osobnego urządzenia i na razie ich nie planujemy.

- **Gotowe, gdy:** V steruje urządzeniami symulowanego domu, a „wychodzę” gasi światła.

| Nr | Zadanie | Gałąź | Gotowe, gdy |
|---|---|---|---|
| 5.1 | Próba techniczna: kontener, jedna lampa, token | `core/simulated-home`, razem z 5.2 | Home Assistant działa w Docker Desktop, rdzeń zapala lampę tokenem konta bez uprawnień administratora i odczytuje jej pokój, stan wraca po restarcie, a zużycie RAM jest zapisane |
| 5.2 | Symulowany dom: wszystkie urządzenia, pilot symulacji i skrypt | `core/simulated-home` | jedno polecenie stawia dom od zera, drugie przywraca stan początkowy, każde urządzenie z tabeli da się przełączyć na stronie, a obie awarie działają |
| 5.2a | Adres z ustawień modułu w polu `network` | `core/network-setting` | moduł może wpisać `"setting:address"` zamiast adresu, pilnuje tego test kontraktu, a Ustawienia pokazują „adres podany przez użytkownika” |
| 5.2b | Upraszczanie tekstu i ostrożne dopasowanie nazw z `apps` w `ModuleSdk`, po scaleniu 3.2. Luźne szukanie zostaje w `memory`, bo przy sterowaniu domem mogłoby trafić w złe urządzenie | `core/name-matching` | `apps` korzysta z obu funkcji, a `files`, `reminders` i `memory` z upraszczania tekstu. Ich testy przechodzą bez zmian, a osobne testy sprawdzają odmianę nazw z domu, np. „lampa” i „lampę” |
| 5.3 | Moduł `home`: odczyt, światła, gniazdka | `modul/home` | „zgaś wszystkie światła” i „cofnij” przywracają dokładnie poprzednie jasności i kolory, a lampka, która nie odpowiada, daje jasny komunikat |
| 5.4 | Moduł `home`: rolety, ogrzewanie, zamek | `modul/home` | V nie twierdzi, że roleta jest zasłonięta, gdy jeszcze jedzie, a otwarcie zamka zawsze zaczyna się od pytania albo stałej zgody |
| 5.5 | Dom w rutynach, po zadaniu 3.3 | `modul/home` | „wychodzę” działa jednym zdaniem, także bez modelu, a tryb pracy i gry ustawiają światła |
| 5.6 | Zestaw poleceń o domu, po 5.4 | `core/stage-5-check` | około 25 poleceń po polsku jest zmierzonych, a starsze nie wypadają gorzej |
| 5.7 | Przeniesienie domu na inne urządzenie ([0043](decyzje/0043-dom-przenosny-kontener.md)) | `core/home-move` | kopia domu rusza w drugim, czystym kontenerze pod innym adresem, a V steruje nią po zmianie samego adresu i tokenu |

**Kolejność:** 5.1 i 5.2 od razu, reszta jak w tabeli, po etapach 3 i 4. Prawdziwych urządzeń na razie nie planujemy, a Home Assistant zostaje na tym samym komputerze ([0043](decyzje/0043-dom-przenosny-kontener.md)). Próba 5.7 odbywa się na jednym komputerze, a prawdziwe przeniesienie wymaga jeszcze połączenia między urządzeniami, czyli rozstrzygnięcia [U6](dostep.md).

## Etap 6. Rozszerzenia

**Ustalone** są tematy 6.1–6.4 ([0041](decyzje/0041-kopia-i-zaznaczony-tekst.md), [0044](decyzje/0044-pomysly-do-etapow-3-6.md)). Szczegóły i kolejność to **Propozycja**. Dokładny plan powstanie przed etapem.

| Nr | Temat | Zakres |
|---|---|---|
| 6.1 | Zaznaczony tekst | „przetłumacz to”, „streść”, „co to za błąd?”. Cudzy tekst, więc działa reguła z 3.1 |
| 6.2 | Moduł `projects` | „otwórz projekt X”, niezapisane zmiany w gicie, stan kontenerów. Krok trybu pracy: V otwiera ostatni projekt i mówi, co zostało niedokończone. Niczego nie wysyła do repozytorium |
| 6.3 | Moduł `calendar`, Kalendarz Google | „co mam dziś?”, „dodaj spotkanie jutro o 15”, zmiana i usunięcie, przypomnienia, kafelek „Nadchodzi” i „Dzień dobry” |
| 6.4 | Moduł `notes` | „zanotuj…”, „pokaż notatki o…”. Zwykłe pliki Markdown w wybranym folderze, więc da się je otworzyć bez V |
| 6.5 | Dokumenty | „znajdź umowę z operatorem i powiedz, do kiedy trwa” |
| 6.6 | Ekran | „co oznacza ten błąd?” na podstawie zrzutu na żądanie |

**Kalendarz Google, na co uważać:**

- **Własna aplikacja w Google.** Trzeba wybrać tryb „Personal”: działa tylko dla konta właściciela, nie wymaga weryfikacji, a [dostęp nie wygasa po 7 dniach](https://support.google.com/cloud/answer/15549945) jak w trybie testowym. Wyboru nie da się później zmienić, więc instrukcja musi to mówić wprost.
- **Zgody.** Odczyt i własne wydarzenie nie pytają, bo zmianę da się cofnąć. Wydarzenie z gośćmi pyta zawsze, bo Google wysyła im wiadomości.
- **Cudzy tekst.** Opisy zaproszeń piszą inni, więc po ich odczytaniu stałe zgody nie działają do końca polecenia.

## Na później

- **Inne urządzenia:** drugi komputer, telefon i własny launcher użytkownika. Sposoby połączenia porównuje [dostęp z innych urządzeń](dostep.md).
- **Streszczanie rozmów** na żądanie, po ustaleniu zasad nagrywania.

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
