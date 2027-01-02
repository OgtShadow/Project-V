# 0042. Pełna integracja z Discordem

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
Zadanie 3.9 obejmowało kanały głosowe i mikrofon.

## Decyzja
Użytkownik chce pełnej integracji: wyciszania, udostępniania ekranu i podobnych funkcji.

## Rozważane opcje
- Sterowanie kontem użytkownika z pominięciem oficjalnego API: [Discord tego zabrania](https://support.discord.com/hc/de/articles/115002192352-Automatisierte-Benutzeraccounts-Self-Bots) i może za to usunąć konto. Odpada.
- Klikanie w oknie Discorda: psuje się przy każdej zmianie wyglądu. Odpada.

## Skutki
Proponowana lista funkcji i poziomy zgody są w [planie](../plan.md#discord-zakres-pełnej-integracji). Udostępniania ekranu i kamery nie ma w oficjalnej dokumentacji lokalnego sterowania, więc mogą nie zadziałać albo przestać działać po aktualizacji Discorda.
