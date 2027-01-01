# 0006. Dane nie wychodzą bez powodu, a połączeń przychodzących nie tworzymy bez potrzeby

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Asystent ma dostęp do prywatnych danych i do komputera.

## Decyzja
Model działa lokalnie i nie wysyła danych na zewnątrz bez powodu. Nie powstają połączenia przychodzące dla zadań, które ich nie wymagają.

## Rozważane opcje
Pełne odcięcie od internetu: nie zostało wybrane, bo niektóre zadania mogą mieć uzasadniony powód.

## Skutki
Moduł wymienia adresy, z którymi się łączy. Zwykłe połączenia nie wymagają pytania, co doprecyzowuje [0013](0013-siec-bez-pytania.md). Funkcje chmurowe Ollamy wyłączamy.
