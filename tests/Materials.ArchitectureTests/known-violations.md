# Znane naruszenia reguł architektury

Reguły z `ArchitectureTests` sprawdzają graf projektów serwisu (referencje zestawów) i granice obszarów wewnątrz warstw
(Katalog, Biblioteka, ContextMap, bloki wspólne — przestrzenie nazw). Raport: ustawić `MATERIALS_ARCH_REPORT` na istniejący
katalog i uruchomić testy klasy `Materials.ArchitectureTests.ArchitectureTests` — lista naruszeń każdej reguły trafi do
`<reguła>.txt`. Format: typ naruszający -> typy, od których nie wolno mu zależeć.

Żadna reguła nie jest pominięta; brak znanych naruszeń.
