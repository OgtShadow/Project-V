# Moduł system

**Stan:** zbudowany w zadaniu 1.6 na gałęzi `modul/system`. Kod: `modules/system/`. Zadanie 3.7 dodało obciążenie, blokadę, uśpienie i wyłączenie (gałąź `modul/system-power`). Czeka na próbę w Windows.

## Zakres

Stan komputera: dyski, pamięć, karta graficzna i to, co go obciąża. Do tego blokada ekranu, uśpienie, wyłączenie i ponowne uruchomienie.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `system_disks` | brak | 0 | nie dotyczy |
| `system_memory` | brak | 0 | nie dotyczy |
| `system_gpu` | brak | 0 | nie dotyczy |
| `system_load` | brak | 0 | nie dotyczy |
| `system_lock` | brak | 1 | nie, ekran odblokowuje użytkownik |
| `system_sleep` | brak | 1 | `system_keep_on` przez 5 sekund |
| `system_shutdown` | `minutes` (opcjonalne) | 2 | `system_keep_on` do chwili wyłączenia |
| `system_restart` | `minutes` (opcjonalne) | 2 | `system_keep_on` do chwili wyłączenia |
| `system_keep_on` | brak | 1 | nie, trzeba wydać polecenie jeszcze raz |

Wielkości są w takich samych jednostkach jak w Windowsie. Dyski wymienne i sieciowe są pomijane.

`system_load` mierzy procesor przez sekundę i podaje pięć programów, które najbardziej obciążają procesor, oraz pięć, które zajmują najwięcej pamięci. Pamięć to prywatna część programu w RAM. W Windows obie liczby pochodzą z jednego zapytania do systemu, więc widać też Dockera (jako „Docker/WSL”) i programy systemowe, bez uprawnień administratora.

## Podpowiedź (zadanie 3.8)

`system_disks` zgłasza podpowiedź, gdy na dysku zostało mniej niż 10% miejsca i jednocześnie mniej niż 30 GB (**Propozycja** progów).

## Wyłączanie

- **Minuta na rozmyślenie się.** Po zgodzie zawsze zostaje co najmniej 60 sekund. Na minutę przed końcem V pokazuje powiadomienie z przyciskiem „Nie wyłączaj”, także nad grą. Działa też „cofnij” i „nie wyłączaj komputera”.
- **Niezapisana praca.** Odlicza moduł, a nie Windows, bo wyłączenie z opóźnieniem zamyka w Windows programy siłą. Dzięki temu program z niezapisaną pracą może zatrzymać wyłączanie i zapytać o zapis.
- **Bez V nic się nie dzieje.** Plan nie zostaje w Windows, więc zamknięcie V go odwołuje.
- **Po przebudzeniu.** Gdy komputer przespał porę wyłączenia, plan przepada.
- **Propozycja:** „wyłącz komputer za 30 minut”. Plan etapu przewidywał tylko wyłączenie od razu.
- **Propozycja:** blokada i uśpienie mają poziom 1, więc V nie pyta o zgodę. Programy zostają otwarte i nic nie ginie.

Uśpienie nie gubi kolejki ani przypomnień: kolejka jest w bazie, a przypomnienia i pory rutyn porównują się z zegarem po przebudzeniu.

## Uprawnienia

Miejsce działania: węzeł w Windows (`desktop`), bo kontener widzi inne dyski i inną pamięć. Sieć: brak. Foldery: brak. Zwykłe konto użytkownika.

Dane karty podaje `nvidia-smi`, instalowany razem ze sterownikiem NVIDIA.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Windows odmawia uśpienia lub wyłączenia | V pokazuje powiadomienie, a komputer działa dalej |
| Nic nie było zaplanowane, a użytkownik odwołuje | odpowiedź jest zwykła, a nie jak przy awarii: komputer zostaje włączony |
| Brak karty NVIDIA lub sterownika | V mówi, że nie może odczytać karty. Pozostałe narzędzia działają |

## Testy

- **Testy modułu** (`modules/system/tests/`): opis danych, brak karty, odczyt prawdziwego komputera oraz plan wyłączenia na sztucznym zegarze. Żaden test nie usypia ani nie wyłącza komputera.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/system/`): odczyt na docelowym komputerze.
