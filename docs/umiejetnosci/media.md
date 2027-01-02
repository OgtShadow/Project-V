# Moduł media

**Stan:** zbudowany w zadaniu 2.12 na gałęzi `modul/media`. Kod: `modules/media/`.

## Zakres

Muzyka w Spotify: włączanie, pauza, zmiana utworu i głośność. Działa tak jak klawisze multimedialne, przez [sesje multimedialne Windows](https://learn.microsoft.com/en-us/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager), więc bez konta i internetu.

Poza zakresem jest wybór utworu, wykonawcy i playlisty, bo wymaga logowania do Spotify.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `media_status` | brak | 0 | nie dotyczy |
| `media_play` | brak | 1 | pauza |
| `media_pause` | brak | 1 | wznowienie |
| `media_next` | brak | 1 | powrót do poprzedniego utworu |
| `media_previous` | brak | 1 | powrót do utworu, który grał |
| `media_restore` | dane z dziennika cofania | 1 | używa go tylko „cofnij” |
| `media_volume` | `percent` od 0 do 100 albo `change`, np. `-20` | 1 | poprzednia głośność |

- **Głośność** dotyczy tylko Spotify. To ten sam suwak co w mikserze głośności Windows, więc gra i rozmowa na Discordzie zostają tak głośne, jak były. Samo „ciszej” lub „głośniej” zmienia ją o 20.
- **Poprzedni utwór.** W środku utworu Spotify najpierw wraca na jego początek, dlatego moduł naciska „poprzedni” drugi raz.
- Narzędzie czeka, aż zmianę widać w Spotify, i podaje tytuł, który naprawdę gra.

**Bez modelu** działają krótkie zdania: „pauza”, „zatrzymaj muzykę”, „włącz muzykę”, „graj”, „następny utwór”, „poprzedni utwór”, „głośniej”, „ciszej”, „głośność 30”. Całą listę ma `phrases` w `module.json`.

## Uprawnienia

Miejsce działania: `desktop`. Sieć: brak. Foldery: brak. Uprawnienia administratora nie są potrzebne.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Spotify jest zamknięte | przy „włącz muzykę” rdzeń otwiera je narzędziem `apps_open` (pole `uses`) i próbuje jeszcze raz, także bez modelu |
| Spotify dopiero się uruchamia | moduł czeka do 20 sekund |
| W Spotify nic nie wybrano | V prosi, żeby raz włączyć tam muzykę |
| Nie było jeszcze dźwięku od uruchomienia Spotify | głośności nie da się zmienić, V mówi dlaczego |
| „Cofnij”, gdy gra już zupełnie inny utwór | moduł sprawdza sąsiedni utwór i mówi, że tamtego nie ma obok |

## Testy

- **Testy modułu** (`modules/media/tests/`): na atrapie odtwarzacza, razem z cofaniem i brakiem gotowości.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/media/`): stan i głośność. Wymagają Spotify, które już coś zagrało.
- **Zestaw poleceń:** siedem poleceń po polsku.
- **Ręcznie na Windows:** prawdziwe Spotify.
