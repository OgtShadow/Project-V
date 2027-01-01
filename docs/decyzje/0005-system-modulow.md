# 0005. Podstawą jest prosty system niezależnych modułów

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
System ma być łatwy do rozbudowy.

## Decyzja
Każda umiejętność jest niezależnym modułem. Moduły najwyżej udostępniają sobie narzędzia. System modułów powstaje jako pierwszy.

## Rozważane opcje
Innych opcji użytkownik nie rozważał. Sposób techniczny (osobne procesy MCP) przyjęto w [0015](0015-architektura-i-plan-etapu-1.md).

## Skutki
Dodanie modułu nie może wymagać zmiany rdzenia. Sprawdza to zadanie 1.6 w [planie](../plan.md). Narzędzia kilku modułów łączy rdzeń, a nie moduły między sobą.
