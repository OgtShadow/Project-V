# 0040. Plan etapu 4 przyjęty: głos

- Data: 2027-01-02
- Stan: przyjęta

## Kontekst
Decyzja [0031](0031-budzenie-zwrotem.md) ustaliła sposób budzenia, ale nie plan całego głosu.

## Decyzja
Użytkownik przyjął plan opisany w pliku [Głos](../glos.md) i zadania z [planu](../plan.md#etap-4-głos-po-polsku). Najważniejsze punkty:

- cała mowa działa na procesorze i lokalnie;
- przytrzymanie `Win + Alt + V` włącza mikrofon, a budzenie zwrotem dochodzi później;
- na głos V odpowiada głosem, najwyżej dwoma zdaniami;
- zgoda głosem wymaga nazwania czynności, np. „tak, zamknij”;
- etap zaczyna się od próby na głosie użytkownika. Nagrania zostają na jego komputerze i znikają po próbie.

Do etapu dochodzą dwa pomysły: dyktowanie do dowolnego programu i wyciszanie Discorda, gdy użytkownik mówi do V.

## Rozważane opcje
Mowa na karcie graficznej albo słuchanie przez sam model: głos zabierałby pamięć grom albo nie działał podczas gry. Pozostałe porównania są w pliku [Głos](../glos.md#wybór-narzędzi).

## Skutki
Powstaje osobny program `ProjectV.Voice` w Windows. Budzenie zwrotem powstanie tylko wtedy, gdy przejdzie próbę. Nie wiadomo jeszcze, czy użytkownik używa słuchawek, czy głośników, a od tego zależy usuwanie echa.
