# 0025. Pasek tylko do pisania, kafelki o zmiennej szerokości

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
Doprecyzowuje decyzję [0023](0023-szybki-pasek-i-kafelki.md) po obejrzeniu makiety.

## Decyzja
- Szybki pasek służy tylko do pisania. Kliknięcie w pasek go chowa, a kliknięcie w logo otwiera aplikację.
- Pasek nie ma stałej szerokości. Jego prawa strona stale rozmywa się w gwiezdny pył, a miejsca przybywa w miarę pisania.
- Pytanie o zgodę przychodzi jako powiadomienie i można odpowiedzieć na nie od razu w nim. Kliknięcie w powiadomienie otwiera aplikację.
- Kafelki w oknie można poszerzać i zwężać według upodobań użytkownika.
- Zgody i Moduły są częścią Ustawień, a nie osobnymi działami.

## Rozważane opcje
Pasek, który pokazuje też odpowiedzi, kroki i pytania o zgodę: wcześniejsza propozycja Claude'a, zastąpiona.

## Skutki
Przyciski powiadomienia obsługuje program V, a model nie ma do nich dostępu. Powiadomienie nie przejmuje klawiatury, więc przypadkowy `Enter` niczego nie zatwierdzi. Pasek wymaga przezroczystego okna, co trzeba sprawdzić w próbie technicznej. Szczegóły opisuje [interfejs](../interfejs.md).

## Uzupełnienie
2027-01-01, użytkownik przyjął też szczegóły: lewa krawędź paska stoi w miejscu, a pasek rośnie do ok. 3/4 szerokości ekranu. Poza paskiem pył jest fioletowy. Odpowiedzi i postęp przychodzą w powiadomieniach. Kafelki mają uchwyty do zmiany rozmiaru, a „Przywróć” w Ustawieniach wraca do układu początkowego.
