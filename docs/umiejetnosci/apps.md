# Moduł apps: programy

**Stan:** plan, zadanie 1.5. Zakres przyjęty razem z etapem 1. W prototypie istnieją wyszukiwanie i otwieranie, pod nazwami `find_apps` i `open_app`.

## Zakres

Otwieranie i zamykanie programów z menu Start. Moduł nie zna trybów pracy ani gry, tylko udostępnia narzędzia, z których tryby korzystają.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `apps_find` | `query` | 0 | nie dotyczy |
| `apps_open` | `name` | 1 | `apps_close`, tylko jeśli program uruchomił V |
| `apps_close` | `name` | 2 | brak: ponowne otwarcie nie przywraca otwartych dokumentów. Można nadać stałą zgodę, np. dla trybu gry |

`apps_close` prosi program o zamknięcie, tak jak kliknięcie krzyżyka, więc program może zapytać o zapis. Nigdy nie przerywa procesu siłą.

## Uprawnienia

Miejsce działania: węzeł w Windows (`desktop`). Sieć: brak. Foldery: odczyt menu Start. Zwykłe konto użytkownika.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Brak programu | V mówi, że go nie znalazł, i niczego nie uruchamia |
| Kilka pasujących | V pyta, o który chodzi |
| Program nie chce się zamknąć | V zgłasza to i zostawia program otwarty |

## Testy

Dopasowanie nazw, także odmienionych („otwórz discorda”), brak wyniku, kilka wyników, cofnięcie otwarcia oraz wspólne testy kontraktu.
