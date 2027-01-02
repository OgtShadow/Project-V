# Moduł files

**Stan:** zbudowany w zadaniu 2.10 na gałęzi `modul/files`. Kod: `modules/files/`.

## Zakres

Szukanie i porządkowanie plików w folderach Pobrane i OneDrive ([0028](../decyzje/0028-moduly-etapu-2.md)). Moduł patrzy tylko na nazwy, rozmiary i daty. Nie otwiera plików, niczego nie usuwa i niczego nie nadpisuje.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `files_find` | `name`, opcjonalnie `folder`, `kind`, `days` | 0 | nie dotyczy |
| `files_list` | `folder` | 0 | nie dotyczy |
| `files_old_installers` | brak | 0 | nie dotyczy |
| `files_open_folder` | `folder` | 1 | nie, okno zamyka użytkownik |
| `files_plan_cleanup` | `folder`, `by`: `kind` albo `month` | 0 | nie dotyczy, tylko zapisuje plan |
| `files_plan_move` | `folder`, `to` oraz `name` lub `kind` | 0 | nie dotyczy, tylko zapisuje plan |
| `files_show_plan` | `plan`, `folder` | 0 | pokazuje plan w pytaniu o zgodę |
| `files_apply_plan` | `plan`, `folder` | 2 | `files_undo_plan` |
| `files_undo_plan` | `plan` | 1 | używa go tylko „cofnij” |

## Przebieg

1. „Posprzątaj pobrane” tworzy plan. Pliki z tego folderu, bez podfolderów, trafią do folderów w jego środku: Dokumenty, Obrazy, Filmy, Muzyka, Archiwa i Instalatory albo do folderów miesięcy.
2. V pyta o zgodę i pokazuje liczby, przykładowe nazwy oraz to, co zostaje i dlaczego. Pokazuje je moduł, a nie model, więc model nie może ich przekręcić.
3. Po zgodzie moduł wykonuje dokładnie ten plan. Plik zmieniony w międzyczasie zostaje na miejscu.
4. „Cofnij” przywraca pliki, także po restarcie, i usuwa puste foldery, które powstały przy porządkach.

Stała zgoda dotyczy jednego folderu.

## Podpowiedź (zadanie 3.8)

Gdy w Pobranych leżą programy instalacyjne starsze niż 30 dni, razem co najmniej 1 GB, moduł zgłasza podpowiedź. Przycisk „Otwórz folder” pokazuje Pobrane w Eksploratorze, bo V niczego nie usuwa. Progi i otwieranie folderu to **Propozycja**.

## Co moduł omija

- każdy folder z `.git`, razem z zawartością, oraz skróty do innych folderów;
- pliki dostępne tylko w chmurze, żeby nie pobierać ich z OneDrive;
- pliki ukryte, systemowe, jeszcze pobierane i zapisane przed chwilą;
- pliki nieznanego rodzaju.

## Uprawnienia

Miejsce działania: `desktop`. Sieć: brak. Foldery: Pobrane i OneDrive. Ich położenie moduł czyta z ustawień Windows. Plik `folders.json` w folderze danych modułu podmienia je, co służy do prób na kopiach.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Folder spoza listy, ścieżka z `..` lub literą dysku | odmowa |
| W folderze docelowym jest już taka nazwa | plan dodaje numer, np. `umowa (2).pdf`, i mówi o tym w pytaniu |
| Nazwa zajęta dopiero po ułożeniu planu | ten plik zostaje, V wymienia go w odpowiedzi |
| Plik otwarty w innym programie | zostaje, reszta idzie dalej |
| Plan już wykorzystany | trzeba ułożyć nowy |
| Przy cofaniu plik jest zmieniony albo stare miejsce zajęte | ten plik zostaje tam, gdzie jest, V podaje powód |

## Testy

- **Testy modułu** (`modules/files/tests/`): na prawdziwych plikach w folderze tymczasowym. Stan po cofnięciu musi być identyczny ze stanem sprzed porządków.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/files/`): tylko odczyt i odmowy, niczego nie przenosi.
- **Zestaw poleceń:** pięć poleceń po polsku.
- **Ręcznie na Windows:** porządki na folderach próbnych, nigdy na prawdziwych.
