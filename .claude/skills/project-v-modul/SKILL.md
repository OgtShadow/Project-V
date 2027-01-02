---
name: project-v-modul
description: Tworzenie, zmiana i przegląd modułu (umiejętności) asystenta Project-V. Użyj, gdy dodajesz moduł lub narzędzie, zmieniasz to, co moduł udostępnia, albo sprawdzasz, czy moduł spełnia zasady.
---

# Moduł w Project-V

Cel: dodanie modułu ma być proste i nie wymagać zmian w innych modułach.

Dokładny kontrakt, czyli układ folderów, plik `module.json`, nazwy narzędzi, poziomy ryzyka i cofanie, opisuje rozdział „Moduły” w `docs/architektura.md`. Przeczytaj go przed pracą. Jeśli ten skill mówi co innego, zgłoś to i nie zgaduj. Zanim zaczniesz, zastosuj też skill `project-v-praca`.

## Zasady ustalone z użytkownikiem

1. **Niezależność.** Moduł jest obiektowo niezależny. Nie odwołuje się do klas, plików ani danych innego modułu. Moduły mogą najwyżej udostępniać sobie narzędzia, a cudze narzędzie moduł wywołuje zawsze przez rdzeń.
2. **Model wybiera narzędzia.** Moduł udostępnia konkretne narzędzia, a model dobiera je do polecenia. Złożone zadanie, np. „zaczynam pracę”, to połączenie narzędzi z wielu modułów, a nie moduł, który zna pozostałe.
3. **Sieć tylko wtedy, gdy zadanie jej potrzebuje.** Zwykłe połączenie, np. sprawdzenie pogody, nie wymaga pytania użytkownika. Moduł, którego zadanie nie potrzebuje sieci, z niej nie korzysta, nie wysyła danych bez powodu i nie otwiera połączeń przychodzących. Adresy, z którymi się łączy, są wypisane w jego kontrakcie.
4. **Wszystko w dzienniku.** Każde działanie jest zapisywane. Działania, które da się cofnąć, trafiają do osobnego dziennika cofania razem z danymi potrzebnymi do cofnięcia. Pozostałe są tylko logowane.
5. **Pytanie przed nieodwracalnym.** Przed działaniem, którego nie da się cofnąć, asystent pyta o zgodę. Użytkownik może nadać ją danemu zadaniu na stałe. Wpis w dzienniku powstaje zawsze.
6. **Docker, gdy to możliwe.** Moduł działa w kontenerze, chyba że potrzebuje pulpitu Windows, np. otwiera programy. Miejsce działania określa kontrakt.
7. **Działa bez modelu.** Narzędzie musi dać się wywołać bez modelu językowego, żeby podstawowe polecenia działały, gdy model jest niedostępny.
8. **Własna gałąź, dokumentacja i testy.** Bez nich moduł nie jest skończony.

## Jak dodać moduł

1. Sprawdź, czy moduł jest w zatwierdzonym planie.
2. Opisz go w `docs/umiejetnosci/<nazwa>.md`, zanim powstanie kod: do czego służy, jakie ma narzędzia i parametry, poziom ryzyka każdego z nich, co da się cofnąć, z jakimi adresami się łączy, gdzie działa i jakie zwraca błędy. Uzyskaj zgodę użytkownika.
3. Utwórz gałąź `modul/<nazwa>` z aktualnego `main`.
4. Utwórz moduł skryptem `scripts/new-module.ps1 <nazwa> "<opis>"`, a dla modułu z pulpitu dodaj `-RunsOn desktop`. Skrypt zakłada kod, testy, zapytania Bruno i wpisy w rozwiązaniu, a istniejący dokument modułu zostawia bez zmian.
5. Napisz moduł według kontraktu. Rdzeń sam wykrywa moduł na podstawie jego `module.json`. Jeśli trzeba zmienić kod rdzenia lub innego modułu, zatrzymaj się, bo to brak w kontrakcie. Taką zmianę planuje się i scala wcześniej, na gałęzi `core/<temat>`.
6. Napisz testy w osobnym projekcie testowym tego modułu i uruchom wspólne testy kontraktu. Zapytania Bruno do narzędzi modułu leżą w `tests/bruno/modules/<nazwa>/`.
7. Uzupełnij dokumentację o to, co wyszło inaczej, i zaktualizuj `docs/plan.md`.

## Projektowanie narzędzi

- Jedno narzędzie robi jedną rzecz. Nazwa i opis mówią modelowi, kiedy go użyć.
- Argumenty są proste i sprawdzane w kodzie. Model może podać dowolną wartość.
- Nie twórz narzędzia, które wykonuje dowolne polecenie systemowe albo otwiera dowolną ścieżkę.
- Każde narzędzie ma w `module.json` pole `title`: krótki rzeczownikowy opis dla użytkownika, np. „Zamknięcie programu {name}”. Nazwa w klamrach wstawia argument, a argumenty pominięte w tytule pokazuje pytanie o zgodę. Narzędzie poziomu 2 ma też `button`, np. „Zamknij”.
- Większą zmianę dziel na dwa narzędzia: plan (poziom 0), który zapisuje dokładną listę i zwraca jej numer, oraz wykonanie planu (poziom 2). Pole `preview` wskazuje narzędzie, które po polsku pokazuje w pytaniu o zgodę, co dokładnie się stanie. Zwraca ono `ToolResult.Preview` z całym planem, bez numeru planu, bo zgoda udzielona z wyprzedzeniem w kolejce liczy się tylko dla identycznego planu. Wzorem jest `modules/files`.
- O zgodzie i poziomie ryzyka decyduje kod rdzenia, a nie model ani opis narzędzia.
- Wynik mówi, co faktycznie zrobiono. Błąd mówi, co poszło nie tak i co można zrobić dalej.
- Dziennik cofania prowadzi rdzeń, a moduł przekazuje mu dane potrzebne do cofnięcia tak, jak opisuje kontrakt. Moduł, który zmienia wiele rzeczy naraz, zapisuje je przed każdą zmianą.
- Powtórzone wywołanie niczego nie psuje. Jeśli stan już jest taki, jak trzeba, narzędzie to mówi i nie zapisuje danych cofania.
- Nieudane cofnięcie też musi być widoczne w dzienniku.
- Własne dane zapisuj tylko przez `ModuleData`. Ten folder przeżywa restart i aktualizację, a folder programu nie.
- Moduł z rdzenia może odezwać się sam przez `INotices`, np. z przypomnieniem. Rdzeń przechowa to do zamknięcia przez użytkownika. Przycisk pod powiadomieniem wywołuje tylko narzędzie tego samego modułu.
- Moduł, który potrzebuje funkcji Windows z przestrzeni `Windows.*`, ustawia w swoim projekcie i w projekcie testów `net10.0-windows10.0.19041.0` oraz `EnableWindowsTargeting`. Buduje się wtedy wszędzie, a wzorem jest `modules/media`.
- Najczęstsze krótkie polecenia wpisz w `phrases` narzędzia, np. „pauza”. Działają wtedy od razu i bez modelu. Wzorem są `modules/media` i `modules/apps`, a zdania nie mogą pasować do dwóch narzędzi.
- Działanie, którego nikt nie powinien zatwierdzić na zapas (np. kamera), ma poziom 2 i `"alwaysAsk": true`.
- Narzędzie, które zwraca tekst napisany przez kogoś innego (dokument, strona, wiadomość), ma w `module.json` pole `"foreign": true`. Po jego użyciu V do końca polecenia pyta mimo stałych zgód.
- Gdy narzędzie nie może działać bez cudzego, np. program jest zamknięty, wpisz tamto w `uses` i zwróć `ToolResult.NeedsFirst`. Nie licz na to, że model sam połączy oba narzędzia. Wzorem jest `modules/media`.
- Moduł, który zna terminy, wskazuje w `module.json` pole `upcoming`: narzędzie poziomu 0 bez parametrów, które zwraca `ToolResult.WithUpcoming`. Okno samo pokaże je w „Nadchodzi”. Wzorem jest `modules/reminders`.
- Moduł, który przechowuje wiedzę o użytkowniku, wskazuje w `module.json` pole `facts`. Rdzeń dokleja te fakty do rozmowy i pyta o zgodę na ich zmianę po przeczytaniu cudzego tekstu. Wzorem jest `modules/memory`.
- `undo` musi wskazywać inne narzędzie. Gdy brakuje naturalnej pary, dodaj `<moduł>_restore` z opisem „Used only by undo”.
- Model nie zna bieżącej daty. Narzędzie, które jej potrzebuje, przyjmuje słowa takie jak `tomorrow` albo liczbę minut i samo liczy termin.

## Testy modułu

- Logika bez modelu, sieci i prawdziwego systemu: to, co zewnętrzne, zastąp atrapą.
- Każde narzędzie: poprawne użycie, błędne argumenty i błąd systemu.
- Każde działanie odwracalne: wykonaj, cofnij i porównaj stan z początkowym.
- Uruchomienie modułu jako osobnego procesu i odczyt listy jego narzędzi.
- Dwa szybkie wywołania i natychmiastowe cofnięcie, bo system może wykonać polecenie z opóźnieniem.
- Osobno wypisz, co trzeba sprawdzić ręcznie na komputerze użytkownika.

## Przegląd przed scaleniem

- Czy po usunięciu modułu reszta dalej działa?
- Czy gałąź zmienia tylko ten moduł, jego testy, dokumentację, wpis w planie i plik rozwiązania?
- Czy jest jakiekolwiek połączenie sieciowe, którego nie opisuje dokumentacja?
- Czy każde działanie zostawia ślad we właściwym dzienniku?
- Czy testy modułu i wspólne testy kontraktu przechodzą, a dokumentacja zgadza się z kodem?
