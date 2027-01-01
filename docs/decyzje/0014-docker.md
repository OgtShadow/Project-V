# 0014. Co się da, działa w Dockerze

- Data: 2027-01-01
- Stan: przyjęta

## Kontekst
System ma się łatwo wdrażać na innych urządzeniach.

## Decyzja
Części systemu uruchamiamy w Dockerze wszędzie tam, gdzie to możliwe.

## Rozważane opcje
Całość poza Dockerem, jak w szkicu: zastąpiona.

## Skutki
Moduły wymagające pulpitu Windows zostają poza kontenerem. Konkretny podział przyjęto w [0015](0015-architektura-i-plan-etapu-1.md).
