# Moduł system

**Stan:** zbudowany w zadaniu 1.6 na gałęzi `modul/system`. Kod: `modules/system/`. To sprawdzian fundamentu: moduł powstał z szablonu i nie zmienił żadnego pliku rdzenia.

## Zakres

Stan komputera: dyski, pamięć i karta graficzna. Moduł tylko odczytuje.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `system_disks` | brak | 0 | nie dotyczy |
| `system_memory` | brak | 0 | nie dotyczy |
| `system_gpu` | brak | 0 | nie dotyczy |

Wielkości są w takich samych jednostkach jak w Windowsie. Dyski wymienne i sieciowe są pomijane.

## Uprawnienia

Miejsce działania: węzeł w Windows (`desktop`), bo kontener widzi inne dyski i inną pamięć. Sieć: brak. Foldery: brak. Zwykłe konto użytkownika.

Dane karty podaje `nvidia-smi`, instalowany razem ze sterownikiem NVIDIA.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Brak karty NVIDIA lub sterownika | V mówi, że nie może odczytać karty. Pozostałe narzędzia działają |

## Testy

- **Testy modułu** (`modules/system/tests/`): opis danych, brak karty i odczyt prawdziwego komputera.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/system/`): odczyt na docelowym komputerze.
