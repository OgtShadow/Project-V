# 0012. Zgoda na działania nieodwracalne to uprawnienie, które można nadać na stałe

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Pytanie przy każdym powtórzeniu tego samego zadania byłoby uciążliwe.

## Decyzja
V pyta przed działaniem nieodwracalnym. Użytkownik może nadać zadaniu stałą zgodę i wtedy V już o nie nie pyta.

## Rozważane opcje
Poziom zablokowany i potwierdzanie za każdym razem, jak w szkicu: odrzucone.

## Skutki
Zgody trzeba przechowywać, pokazywać i umożliwić ich odwołanie. Sposób opisuje [architektura](../architektura.md). O zgodę na zadanie z kolejki V pyta już przy dodawaniu ([0027](0027-kolejka-i-wygoda-pisania.md)).
