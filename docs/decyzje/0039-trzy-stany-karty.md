# 0039. Trzy stany karty: pełny, oszczędny, poza kartą

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
„Zwolnij kartę” usuwa model w całości, więc podczas gry V rozumie tylko gotowe zdania. Użytkownik chce mieć też wariant pośredni: wolniejszy model, który zajmuje mniej karty.

## Decyzja
Użytkownik wybiera jeden z trzech stanów:

| Stan | Model na karcie | Zostaje dla gry | Do czego |
|---|---|---|---|
| pełny | ok. 9,5 GB | ok. 1,9 GB | praca na co dzień |
| oszczędny | cel: ok. 6 GB | ok. 5 GB | lżejsze gry |
| poza kartą | nic | ok. 11 GB | wymagające gry |

Trzecia kolumna to wyliczenie dla 16 GB, gdy inne programy zajmują ok. 5 GB, jak w pomiarze z zadania 1.7. W stanie oszczędnym V dostaje skrócony kontekst: polecenia mają być dobrze rozumiane, a gorsze może być nawiązywanie do wcześniejszej rozmowy. Jeśli pomiar pokaże, że spowolnienie jest do przyjęcia, przeniesiemy do pamięci RAM jeszcze większą część modelu.

Model ma rozumieć, co robi każdy stan, i dobrać go do zwykłego zdania.

## Rozważane opcje
- Tylko zwolnienie karty: V nie rozumie wtedy swobodnych poleceń.
- Tylko stan oszczędny: wymagającym grom zabrakłoby pamięci.

## Skutki
Powstaje zadanie 3.12 w [planie](../plan.md). To, czym wypełnić stan oszczędny, rozstrzygnie pomiar: Gemma 4 E4B (ok. 5,2 GB, 139 ze 150) albo Gemma 4 12B częściowo w pamięci RAM. Liczba 6 GB jest celem, a nie sztywną granicą.
