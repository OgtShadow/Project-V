# Moduł apps: programy

**Stan:** zbudowany w zadaniu 1.5 na gałęzi `modul/apps`. Zakres przyjęty razem z etapem 1. Kod: `modules/apps/`.

## Zakres

Otwieranie i zamykanie programów z menu Start. Moduł nie zna trybów pracy ani gry, tylko udostępnia narzędzia, z których tryby korzystają.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `apps_find` | `query` | 0 | nie dotyczy |
| `apps_running` | `name` | 0 | nie dotyczy |
| `apps_open` | `name` | 1 | `apps_close`, tylko jeśli program uruchomił V |
| `apps_close` | `name` | 2 | brak: ponowne otwarcie nie przywraca otwartych dokumentów. Można nadać stałą zgodę, np. dla trybu gry |

`apps_close` prosi program o zamknięcie, tak jak kliknięcie krzyżyka, więc program może zapytać o zapis. Nigdy nie przerywa procesu siłą.

Cofnięcie otwarcia używa `apps_close` i nie pyta o zgodę, bo zleca je użytkownik. Jeśli program był już otwarty, `apps_open` tylko pokazuje jego okno i nie ma czego cofać.

**Bez modelu** działają „otwórz …”, „uruchom …”, „odpal …”, „włącz …” i „zamknij …” z nazwą programu, po jednym naraz. Gdy model odpowiada, rozumie je on, bo lepiej radzi sobie z odmianą nazw.

## Wybór programu

Otworzyć można tylko to, co jest w menu Start: nigdy ścieżkę ani polecenie. Programy do odinstalowywania są pomijane. Nazwa pasuje w tej kolejności:

1. dokładna nazwa,
2. część nazwy, np. „chrome” to Google Chrome,
3. nazwa odmieniona, np. „discorda” albo „spotifaja”,
4. część identyfikatora, np. „notepad” to Notatnik.

Liczy się pierwszy krok, w którym coś pasuje. Listę programów moduł pamięta i czyta ponownie, gdy nic nie pasuje.

`apps_running` mówi, czy program działa, także bez okna albo z uprawnieniami administratora. Porównuje tylko nazwy procesów. Rdzeń używa go, gdy karta ma być wolna do zamknięcia programu.

Otwarty program poznajemy po widocznym oknie. Program, który po zamknięciu okna zostaje w zasobniku, np. Discord, liczy się jako zamknięty.

## Uprawnienia

Miejsce działania: węzeł w Windows (`desktop`). Sieć: brak. Foldery: odczyt menu Start. Zwykłe konto użytkownika.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Brak programu | V mówi, że go nie znalazł, i niczego nie uruchamia |
| Kilka pasujących | V pyta, o który chodzi |
| Program nie zamknął się w 5 s | V zgłasza to i zostawia program otwarty. Może czekać na decyzję o zapisie |
| Program nie pokazał okna w 8 s | V mówi, że uruchomił program, ale okna jeszcze nie widać |
| Program działa z uprawnieniami administratora | V go nie widzi, więc go nie zamknie |

## Testy

- **Testy modułu** (`modules/apps/tests/`): dopasowanie nazw, także odmienionych, brak wyniku, kilka wyników, cofnięcie otwarcia, odmowa zamknięcia. Jeden test czyta prawdziwe menu Start i działa tylko na Windowsie.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/apps/`): prawdziwy Notatnik na docelowym komputerze. Otwiera go i zamyka przez cofnięcie.
