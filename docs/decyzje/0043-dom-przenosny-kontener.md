# 0043. Home Assistant w osobnym kontenerze, na razie tylko symulacja

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
Otwarte były dwa pytania: gdzie działa Home Assistant (R6) i jakie prawdziwe urządzenia podłączyć (P8).

## Decyzja
- Home Assistant działa w osobnym kontenerze na tym samym komputerze, a całość da się przenieść na inne urządzenie.
- Na razie istnieje tylko symulowany dom. Prawdziwej integracji nie planujemy.

## Rozważane opcje
Osobne, stale włączone urządzenie od początku: bez prawdziwych urządzeń nic by nie dało.

## Skutki
Zadanie 5.7 zmienia się z pierwszych zakupów w próbę przeniesienia kontenera. Dopóki dom działa na komputerze, wyłączenie komputera wyłącza też automatyzacje. Przy symulacji to nie przeszkadza.
