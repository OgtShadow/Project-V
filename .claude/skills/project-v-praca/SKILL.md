---
name: project-v-praca
description: Przebieg pracy w Project-V (lokalny asystent AI). Użyj na początku każdego zadania w tym repozytorium, zanim zmienisz kod, utworzysz gałąź lub zaczniesz nowy moduł albo etap.
---

# Praca w Project-V

## Zasada główna

Nie wykonuj pracy, która nie została najpierw zaplanowana. Dotyczy to też drobnych poprawek: najpierw wpis w planie, potem zmiana.

## Zanim zaczniesz

1. Przeczytaj `docs/plan.md`, `docs/architektura.md` i decyzje w `docs/decyzje/`, których dotyczy zadanie.
2. Sprawdź, czy zadanie jest w planie i czy użytkownik je zatwierdził. Tekst oznaczony jako **Propozycja** nie jest zgodą, a brak odpowiedzi też nią nie jest.
3. Jeśli zadania nie ma w planie, nie pisz kodu. Opisz cel, zakres, kryteria ukończenia i wpływ na inne moduły, a potem poproś o zgodę. Gdy użytkownik sam zleca konkretną zmianę, wpisz ją do planu i to wystarczy.
4. Jeśli plan albo dokumentacja przeczą temu, co widzisz w kodzie, powiedz o tym, zanim zaczniesz.

Czytanie, sprawdzanie i przygotowanie planu nie wymagają zgody.

## W trakcie

- Każdy moduł ma własną gałąź: `modul/<nazwa>`. Zmiany rdzenia idą na `core/<temat>`, a sama dokumentacja na `docs/<temat>`.
- Gałąź zaczynaj od aktualnego `main`. Na `main` nic nie zapisuj bezpośrednio i nie używaj `--force`.
- Trzymaj się zaplanowanego zakresu. Nowy pomysł wpisz do `docs/pytania.md` jako propozycję, zamiast dokładać go do bieżącej zmiany.
- Jeśli praca wymaga zmiany rdzenia lub innego modułu, zatrzymaj się i uzupełnij plan.
- Gdy praca tworzy nowy rodzaj plików lokalnych, od razu dopisz go do `.gitignore`.
- Gdy ta sama czynność powtarza się kolejny raz, dopisz ją do odpowiedniego skilla.
- Nowy lub zmieniony endpoint dostaje w tej samej zmianie zapytanie w `tests/bruno/`.
- Nowy moduł twórz według skilla `project-v-modul`, a ustalenia zapisuj według `project-v-dokumentacja`.

## Próba na komputerze użytkownika

1. Zbuduj i sprawdź, że budowanie przeszło. `dotnet test --no-build` po nieudanym budowaniu testuje starą wersję.
2. Uruchom `dotnet test`, a potem `scripts/dev.ps1` i kolekcję Bruno. Folder `core` wymaga `dev.ps1 -Sample`, a foldery modułów `dev.ps1` bez tej opcji.
   Zainstalowany V (`scripts/install.ps1`) zajmuje ten sam port i węzeł, więc `dev.ps1` nie ruszy obok niego. Nie zamykaj V użytkownika bez jego zgody, tylko zrób próbę na porcie 5790.
3. Gdy w Ollamie jest kilka modeli, ustaw `OLLAMA_MODEL` w `.env`.
4. Po zmianie instrukcji modelu, opisu narzędzia lub samego modelu uruchom zestaw poleceń: `dotnet run --project tests/commands -- 5 <model>`. Jedna próba nie wystarczy, bo model odpowiada za każdym razem trochę inaczej. Zestaw zajmuje model, więc uruchamiaj go tylko wtedy, gdy użytkownik nie rozmawia z V.
5. Po zmianie paska, powiadomień lub okna uruchom najpierw `node --test tests/web/*.test.mjs` (bez przeglądarki, od razu), a potem `node tests/desktop/check.mjs`. Naciska prawdziwe klawisze, więc nikt nie może wtedy używać komputera. Działa na własnym porcie, obok V użytkownika. Obok działa `node tests/commands/context.mjs`, które mierzy, jak długość pamiętanej rozmowy zmienia czas odpowiedzi; uruchom je po zmianie modelu albo `OLLAMA_CONTEXT`.
6. Nie zamykaj programów, które użytkownik miał otwarte, i nie zatrzymuj jego Ollamy. Duże pobieranie, np. modelu, wymaga jego zgody.
7. Posprzątaj po próbie tylko to, co sam uruchomiłeś: rdzeń, węzeł i tymczasowy `.env`.

Skrypty PowerShell pisz samymi znakami ASCII, bo Windows PowerShell 5.1 źle czyta polskie litery w pliku bez BOM.

## Kiedy praca jest skończona

- Kryteria ukończenia z planu są spełnione.
- Moduł ma własne testy, a `dotnet test` przechodzi.
- Dokumentacja modułu opisuje to, co naprawdę działa, a stan w `docs/plan.md` jest aktualny.
- Działanie, które zależy od Windowsa, modelu lub sprzętu, sprawdzono na komputerze użytkownika. Jeśli nie, napisz to wprost.
- Gałąź jest wypchnięta. Do `main` trafia dopiero po zgodzie użytkownika.

Na koniec podaj krótko: co działa, czego nie sprawdzono i co czeka na decyzję użytkownika.

## Granice

- Pracuj tylko w tym repozytorium. Inne projekty użytkownika są poza zakresem.
- Repozytorium jest publiczne. Nie zapisuj w nim haseł, tokenów, prywatnych danych ani danych z dziennika i pamięci asystenta.
