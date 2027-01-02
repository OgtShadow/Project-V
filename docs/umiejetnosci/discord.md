# Moduł discord

**Stan:** kod i testy na gałęziach `modul/discord` (zadanie 3.9) i `modul/discord-stream` (3.9a). Połączenie, stan i lista kanałów działają z prawdziwym Discordem (2027-01-02), a Discord przyznał też uprawnienia do streamu i kamery. Nie sprawdzono jeszcze: dołączania do kanału, zmian dźwięku, streamu i kamery.

## Zakres

Kanały głosowe i mikrofon w Discordzie na tym komputerze: dołączenie do kanału, wyjście, wyciszenie mikrofonu i dźwięku, głośność wszystkich lub jednej osoby, tłumienie szumów i wybór urządzeń. Do tego stream okna programu i kamera ([0042](../decyzje/0042-pelna-integracja-discord.md)). Moduł nie czyta ani nie wysyła wiadomości.

Discord udostępnia to przez [lokalne RPC](https://docs.discord.com/developers/topics/rpc). Według dokumentacji te uprawnienia są dla zatwierdzonych partnerów, a niezatwierdzona aplikacja działa dla kont z listy testerów. Próba pokazała, że właściciel aplikacji ma dostęp.

## Narzędzia

| Narzędzie | Parametry | Poziom | Cofnięcie |
|---|---|---|---|
| `discord_connect` | `clientId`, potrzebny tylko za pierwszym razem | 1 | brak; dostęp odbiera się w Discordzie, w ustawieniach autoryzowanych aplikacji |
| `discord_status` | brak | 0 | nie dotyczy |
| `discord_channels` | opcjonalnie `server` | 0 | nie dotyczy |
| `discord_join` | `channel`, opcjonalnie `server` | 1 | powrót do poprzedniego kanału albo wyjście |
| `discord_leave` | brak | 1 | powrót do kanału |
| `discord_restore` | dane z dziennika cofania | 1 | używa go tylko „cofnij”; przywraca kanał albo ustawienie |
| `discord_mute`, `discord_unmute` | brak | 1 | jedno cofa drugie |
| `discord_deafen`, `discord_undeafen` | brak | 1 | jedno cofa drugie |
| `discord_volume` | `percent` od 0 do 200 albo `change`, opcjonalnie `person` | 1 | poprzednia głośność |
| `discord_microphone_volume` | `percent` od 0 do 100 albo `change` | 1 | poprzednia głośność |
| `discord_noise` | `state`: „włączone” lub „wyłączone” | 1 | poprzedni stan |
| `discord_device` | `kind`: „mikrofon” lub „głośniki”, `name` | 1 | poprzednie urządzenie |
| `discord_share` | `program`, `channel` | 2, stała zgoda na jeden program na jednym kanale | koniec streamu |
| `discord_share_look` | `program`, `channel` | 0 | używa go tylko pytanie o zgodę |
| `discord_share_choose` | brak | 1, bo wybiera użytkownik w Discordzie | koniec streamu |
| `discord_share_stop` | brak | 1 | brak |
| `discord_camera_on` | brak | 2, pyta za każdym razem | wyłączenie kamery |
| `discord_camera_off` | brak | 1 | brak |

- **Nazwa kanału.** Wielkość liter, polskie znaki, emoji i znaki wokół nazwy nie mają znaczenia. Cała nazwa liczy się bardziej niż jej część. Gdy pasuje kilka kanałów, moduł nic nie robi, a V pyta o serwer.
- **Jedna osoba.** „Ścisz Kubę” działa, gdy ta osoba jest w tym samym kanale. Zmienia to tylko głośność u użytkownika, a inni słyszą ją jak dotąd.
- **Lista kanałów** pokazuje najwyżej 60 pozycji. Gdy jest ich więcej, V podaje serwery z liczbą kanałów i czyta jeden wybrany. Nazwy to tekst innych osób, więc po jej odczytaniu stałe zgody nie działają do końca polecenia.
- **Bez modelu** działają m.in. „wycisz mikrofon”, „włącz mikrofon”, „rozłącz się” i „dołącz do kanału …”.

## Stream i kamera

- **Co widzą inni.** V udostępnia okno jednego programu, a nie ekran. Pytanie podaje tytuł okna, program i liczbę osób na kanale.
- **Jedno okno.** Gdy program ma kilka okien, np. przeglądarka, V nie zgaduje, tylko proponuje wybór w Discordzie. Liczy się nazwa programu, a nie tytuł strony: karta o Factorio nie udaje gry.
- **Stała zgoda** obejmuje jeden program na jednym kanale. Moduł sam sprawdza, czy użytkownik jest teraz na tym kanale.
- **Nieznany stan.** Discord ma tu tylko przełącznik. Gdy nie mówi, czy stream lub kamera działa, V niczego nie przełącza.
- **Inny program.** Gdy Discord potwierdzi inny program niż wybrany, V od razu kończy stream.
- **Oparcie.** Te polecenia opisuje tylko [nieoficjalna dokumentacja](https://docs.discord.food/topics/rpc), więc mogą przestać działać po aktualizacji Discorda.

## Połączenie z Discordem

1. Użytkownik zakłada własną aplikację w [panelu Discorda](https://discord.com/developers/applications) i w OAuth2 dodaje adres `http://127.0.0.1`. Nic pod nim nie nasłuchuje.
2. Mówi V: „połącz Discorda, Client ID …”. Client ID nie jest tajny.
3. Discord pokazuje okno z pytaniem, a użytkownik się zgadza.

V prosi od razu także o stream i kamerę (`rpc.screenshare.*`, `rpc.video.*`), żeby pytać tylko raz. Discord nie opisuje tych uprawnień, więc może odmówić. Wtedy V prosi o samą część podstawową i mówi, czego nie dostał. Gdy odmówi użytkownik, V nie pokazuje drugiego okna.

**Client Secret nie jest potrzebny.** Moduł używa [PKCE](https://docs.discord.com/developers/topics/oauth2), czyli jednorazowego dowodu zamiast sekretu. Klucz dostępu leży w danych modułu, zaszyfrowany przez Windows dla tego konta. Po tygodniu wygasa, a moduł wymienia go na nowy na `discord.com`, bez udziału okna Discorda. O dostęp pyta w Discordzie tylko „połącz Discorda”, żeby okno nie wyskoczyło nad grą. Gdy użytkownik odbierze dostęp w Discordzie, V mówi, żeby połączyć go ponownie.

## Uprawnienia

Miejsce działania: `desktop`. Sieć: `discord.com`, tylko wydanie i odnowienie klucza dostępu. Reszta idzie lokalnym potokiem do programu Discord. Uprawnienia administratora nie są potrzebne.

## Błędy

| Sytuacja | Zachowanie |
|---|---|
| Discord jest zamknięty | rdzeń otwiera go narzędziem `apps_open` i próbuje jeszcze raz; na start Discorda moduł czeka do 20 sekund |
| V nie ma dostępu albo Discord chce zapytać ponownie | V prosi o „połącz Discorda”, za pierwszym razem z Client ID |
| Użytkownik nie zgodził się w oknie Discorda | nic się nie zmienia, a V podaje powód od Discorda |
| Discord nie pozwolił na stream lub kamerę | reszta działa, a V mówi, czego nie może |
| Discord uruchomiono ponownie | moduł łączy się od nowa |

## Testy

- **Testy modułu** (`modules/discord/tests/`): na atrapie, która rozmawia przez prawdziwy potok: logowanie bez sekretu, odmowa części uprawnień, kanały, ustawienia, cofanie, stream, kamera, nieznany stan i zerwane połączenie.
- **Testy kontraktu:** wspólne dla wszystkich modułów.
- **Bruno** (`tests/bruno/modules/discord/`): zły Client ID, bez zmian w Discordzie.
- **Zestaw poleceń:** jedenaście poleceń po polsku.
- **Ręcznie na Windows:** prawdziwy Discord. Do sprawdzenia także: czy wyciszenie zostaje, gdy V się zamknie (według dokumentacji ustawienia wracają wtedy do poprzednich), i czy podczas działania V można je zmienić w samym Discordzie.
