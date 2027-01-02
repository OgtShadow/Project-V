# Moduł weather

**Stan:** zbudowany w zadaniu 2.13 na gałęzi `modul/weather`. Kod: `modules/weather/`.

## Zakres

Pogoda teraz, na najbliższą dobę i na 7 dni dla podanej miejscowości ([0028](../decyzje/0028-moduly-etapu-2.md)).

**Źródło danych:** [Open-Meteo.com](https://open-meteo.com/), licencja [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Dostęp jest darmowy, bez klucza i tylko do użytku niekomercyjnego. Źródło jest też w opisie modułu, który pokażą Ustawienia.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `weather_now` | opcjonalnie `place` | 0 | nie dotyczy |
| `weather_forecast` | opcjonalnie `place` | 0 | nie dotyczy |
| `weather_place` | `place`, puste usuwa zapamiętaną | 1 | `weather_restore` |
| `weather_restore` | dane cofnięcia | 1 | używa go tylko „cofnij” |

## Stała miejscowość

Przy pierwszym pytaniu o pogodę V potrzebuje miejscowości i zapamiętuje ją. Później wystarczy „jaka pogoda?”. Pytanie o inne miasto nie zmienia zapamiętanego.

- Zmiana: „mieszkam w Gdańsku” albo „zmień miejscowość pogody na Gdańsk”.
- Usunięcie: „zapomnij moją miejscowość”.

Zapis leży tylko w folderze danych modułu, w pliku `place.json`.

## Uprawnienia

Miejsce działania: `core`, w kontenerze. Foldery: brak. Sieć: `geocoding-api.open-meteo.com` dostaje nazwę miejscowości, a `api.open-meteo.com` jej współrzędne. Nic więcej nie jest wysyłane. Powtórne pytanie o to samo miejsce w ciągu 30 minut nie łączy się z siecią.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Nie ma podanej ani zapamiętanej miejscowości | V pyta, o którą chodzi |
| Nieznana miejscowość | V mówi, że jej nie ma |
| Kilka miejscowości o tej nazwie | V bierze pierwszą z listy serwisu i podaje województwo oraz kraj; dokładniej: „Opole, Lubelskie” |
| Brak internetu albo serwis nie odpowiada w 10 sekund | jasny komunikat, bez ponawiania |

## Testy

- **Testy modułu** (`modules/weather/tests/`): z atrapą serwisu, bez sieci.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/weather/`): z prawdziwym serwisem, więc potrzebują internetu.
- **Zestaw poleceń:** pięć poleceń po polsku.
