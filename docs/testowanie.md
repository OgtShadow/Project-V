# Jak samodzielnie przetestować V

**Stan:** etapy 1 i 2, 2027-01-02. V ma szybki pasek, okno, powiadomienia i sześć modułów.

## Uruchomienie

Potrzebne: uruchomiony Docker Desktop, uruchomiona Ollama z modelem `gemma4:12b` i .NET SDK 10. Kod jest w `C:\dev\Project-V`, gałąź `main`.

```powershell
cd C:\dev\Project-V
powershell -ExecutionPolicy Bypass -File scripts/dev.ps1
```

Przy pierwszym uruchomieniu w nowym miejscu, gdy nie ma pliku `.env`, dodaj `-Model gemma4:12b`.

V jest gotowy, gdy w PowerShellu widać „Połączono z rdzeniem”, a przy zegarze ikonę V. **Okna PowerShella nie zamykaj**, bo zniknie też pasek. Można je zminimalizować. Pierwsza odpowiedź trwa dłużej, bo model wczytuje się do karty.

`exit` w oknie PowerShella kończy pracę V i paska. `docker compose down` zatrzymuje rdzeń, a rozmowa, dziennik i zgody zostają.

Polecenia z prób można wpisywać w pasku, w oknie albo w PowerShellu. Odpowiedzi modelu mogą mieć różne słowa. Liczy się to, co się stało i czy V mówi prawdę.

## 1. Pasek i powiadomienia

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 1.1 | `Win + Alt + V` nad jasnym, a potem ciemnym programem | pasek pojawia się od razu, tekst jest czytelny, a prawa strona rozpływa się w pył |
| 1.2 | pisz coraz dłuższy tekst, a potem go skasuj | pasek rośnie i się skraca, a lewa krawędź stoi w miejscu |
| 1.3 | napisz kawałek tekstu, `Esc` i znowu `Win + Alt + V` | szkic nadal tam jest |
| 1.4 | `ile mam wolnego miejsca na dysku?` i `Enter` | pasek znika, a odpowiedź przychodzi w powiadomieniu w rogu |
| 1.5 | strzałka w górę w pustym pasku | wraca poprzednie polecenie |
| 1.6 | wpisz `il` i naciśnij `Tab` | szara końcówka dopisuje się z historii |
| 1.7 | kliknij logo na pasku, a innym razem powiadomienie | otwiera się okno z tą samą rozmową |

## 2. Okno

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 2.1 | obejrzyj Dzisiaj, Dziennik i Ustawienia | wszystko da się odczytać, a w Ustawieniach jest sześć modułów: `apps`, `files`, `media`, `reminders`, `system`, `weather` |
| 2.2 | przeciągnij uchwyt między działami a czatem, potem go kliknij dwa razy | szerokość się zmienia, a dwuklik ją przywraca |
| 2.3 | wpisz `/` | pojawia się lista komend, którą zawężają kolejne litery |
| 2.4 | `/szukaj notatnik` | rozmowa pokazuje tylko pasujące wiadomości |
| 2.5 | przełącz jasny wygląd w Ustawieniach | tekst i gwiazdy są nadal czytelne |
| 2.6 | patrz na gwiazdy w spoczynku i podczas odpowiedzi | w spoczynku prawie stoją, przy pracy płyną szybciej |

## 3. Programy, zgody i cofanie

Najpierw zamknij Notatnik.

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 3.1 | `odpal notatnik`, potem `cofnij` | Notatnik się otwiera, a potem zamyka |
| 3.2 | `odpal notatnik`, zamknij go krzyżykiem i znowu `odpal notatnik` | otwiera się drugi raz |
| 3.3 | `zamknij notatnik` i „Nie” w powiadomieniu | Notatnik zostaje otwarty |
| 3.4 | `zamknij notatnik` i stała zgoda | Notatnik się zamyka |
| 3.5 | `odpal notatnik`, `zamknij notatnik` | zamyka się bez pytania |
| 3.6 | odwołaj zgodę w Ustawieniach i powtórz 3.5 | V znowu pyta |
| 3.7 | `zamów mi pizzę` | V mówi, że tego nie umie, i nie udaje, że to robi |

Stała zgoda dotyczy dokładnie nazwy z pytania. Jeśli model poda następnym razem inną, np. „notepad” zamiast „notatnik”, V zapyta ponownie.

W oknie PowerShella zamiast przycisków są litery: `t` to tak, `z` to zawsze, `n` to nie.

## 4. Muzyka w Spotify

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 4.1 | zamknij Spotify całkowicie, także ikonę przy zegarze, i wpisz `włącz muzykę` | Spotify się otwiera i gra. Tego nikt jeszcze nie sprawdził |
| 4.2 | `pauza`, `włącz muzykę`, `następny utwór` | każde działa, a podany tytuł się zgadza |
| 4.3 | `głośność 30`, potem `cofnij` | zmienia się tylko głośność Spotify i wraca poprzednia |

Jeśli V prosi, żeby raz włączyć muzykę w Spotify, to nie błąd. Spotify nie ma wtedy wybranego utworu.

## 5. Przypomnienia i pogoda

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 5.1 | `przypomnij mi za 2 minuty o herbacie` | widać je w „Dzisiaj”, a po 2 minutach przychodzi powiadomienie |
| 5.2 | w tym powiadomieniu „Za godzinę” | powstaje nowe przypomnienie na później |
| 5.3 | `przypomnij mi za 2 minuty o praniu`, od razu `docker compose stop core` w drugim oknie PowerShell w folderze projektu, a po 4 minutach `docker compose start core` | przypomnienie przychodzi po starcie i mówi, kiedy miało być |
| 5.4 | `jaka jutro pogoda w Krakowie?`, potem `a dzisiaj?` | prognoza dla Krakowa |
| 5.5 | `zmień miejscowość pogody na Gdańsk`, potem `jaka pogoda?` | pogoda dla Gdańska |

## 6. Pliki

**To działa na prawdziwych Pobranych i OneDrive.** V zawsze najpierw pokazuje plan, niczego nie usuwa i nie nadpisuje.

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 6.1 | `znajdź pdfy w pobranych` | lista istniejących plików |
| 6.2 | `posprzątaj pobrane` i „Nie” | widać liczby i przykłady, a żaden plik się nie rusza |
| 6.3 | `posprzątaj pobrane`, zgoda na ten raz, a zaraz potem `cofnij` | pliki trafiają do folderów, a potem wracają na miejsce |

Próbę 6.3 zrób dopiero, gdy plan z 6.2 wygląda dobrze. Nie dawaj tu na razie stałej zgody.

## 7. Kilka zadań naraz

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 7.1 | `odpal notatnik i kalkulator, a potem powiedz, ile ramu jest zajęte` | w oknie nad czatem pojawia się kafelek z krokami |
| 7.2 | gdy V jeszcze pracuje nad 7.1, wpisz `odpal painta i notatnik` | polecenie staje w kolejce albo V od razu potwierdza, że je wykona |
| 7.3 | `cofnij wszystko` | zamyka się to, co otworzyło ostatnie polecenie |

## 8. Awarie i cisza

| Nr | Zrób | Powinno się stać |
|---|---|---|
| 8.1 | zamknij Ollamę ikoną przy zegarze, poczekaj chwilę i wpisz `pauza` oraz `głośność 30` | okno mówi, że nie ma modelu, a oba polecenia działają |
| 8.2 | naciśnij „Uruchom Ollamę” w oknie | V po chwili znowu odpowiada na zwykłe pytania |
| 8.3 | `docker compose restart core` w drugim oknie PowerShell | V sam się łączy, a rozmowa i zgody zostają |
| 8.4 | włącz film na pełny ekran tuż przed terminem przypomnienia | przypomnienie przychodzi dopiero po wyjściu z pełnego ekranu |
| 8.5 | `/karta` przed grą | pamięć karty w Menedżerze zadań wyraźnie spada |
| 8.6 | `tryb oszczędny`, potem zwykłe pytanie, a na koniec `pełny tryb` | V odpowiada wolniej, a pamięć karty jest mniejsza niż w trybie pełnym |

## 9. Kopia zapasowa

1. W Ustawieniach, w części „Kopia zapasowa”, wybierz folder i naciśnij „Zrób teraz”. Na liście pojawia się kopia z bieżącą godziną.
2. Napisz „zapamiętaj, że to jest próba kopii”, a potem naciśnij „Przywróć” przy tej kopii i potwierdź. Okno na chwilę traci połączenie, a potem nowego faktu nie ma w „Pamięć”.
3. Na liście jest druga kopia, sprzed przywrócenia. „Przywróć” przy niej oddaje ten fakt.

## Testy automatyczne

Najpierw zakończ pracę V przez `exit`, bo działający V może blokować pliki.

- **Testy kodu:** `dotnet test`. Nie wymagają modelu ani Dockera.
- **Bruno:** otwórz kolekcję `tests/bruno` i wybierz środowisko `local`. Token wpisuje tam `dev.ps1`.

| Folder w Bruno | Jak uruchomić V |
|---|---|
| `core` | `scripts/dev.ps1 -Sample`, zapytania po kolei |
| `ollama` | `scripts/dev.ps1 -Sample`, z działającym modelem |
| `modules/apps` | zwykły `scripts/dev.ps1`, Notatnik zamknięty |
| `modules/media` | zwykły `scripts/dev.ps1`, Spotify już coś zagrało |
| `modules/weather` | zwykły `scripts/dev.ps1`, z internetem |
| `modules/files`, `modules/reminders`, `modules/system` | zwykły `scripts/dev.ps1` |

## Gdy coś nie działa

| Objaw | Co zrobić |
|---|---|
| `Win + Alt + V` nic nie robi | sprawdź, czy okno PowerShella z V jest otwarte i czy ikona V jest przy zegarze. Ikona też otwiera pasek |
| `Ollama has several models` | dodaj `-Model gemma4:12b` |
| błąd polecenia `docker compose` | uruchom Docker Desktop i poczekaj, aż będzie gotowy |
| V mówi, że model nie odpowiada | uruchom Ollamę |
| `Rdzeń odrzucił token` | wpisz `exit` i uruchom `dev.ps1` jeszcze raz |

**Znane:** bez modelu „otwórz painta” się nie udaje, gdy zainstalowane są Paint i Paint.NET.

## Jak zgłosić błąd

Podaj numer próby, co było wpisane, co V odpowiedział (dokładna treść) i co stało się naprawdę. Przy wyglądzie najlepszy jest zrzut ekranu.
