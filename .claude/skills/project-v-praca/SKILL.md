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

- Każdy moduł ma własną gałąź: `modul/<nazwa>`. Zmiany niezwiązane z modułem, np. w dokumentacji ogólnej, dostają osobną gałąź.
- Gałąź zaczynaj od aktualnego `main`. Na `main` nic nie zapisuj bezpośrednio i nie używaj `--force`.
- Trzymaj się zaplanowanego zakresu. Nowy pomysł wpisz do `docs/pytania.md` jako propozycję, zamiast dokładać go do bieżącej zmiany.
- Jeśli praca wymaga zmiany rdzenia lub innego modułu, zatrzymaj się i uzupełnij plan.
- Nowy moduł twórz według skilla `project-v-modul`, a ustalenia zapisuj według `project-v-dokumentacja`.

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
