# Quest-Duell

Kartenduell für die Meta Quest 3 in der echten Umgebung. Edison-Regeln (April 2010), Deutsch und Englisch, Verbindung nur
über Bluetooth. Das Schwesterprojekt für die PICO 4 heißt `Pico-Duell`; beide spielen miteinander.

Alles, was aufs Headset kommt, liegt in `../Duell-Fertig`, dort steht auch die Anleitung dazu (`LIESMICH.txt`).

## Spielen

1. **Deck wählen:** das Deck in der Duel Disk antippen. Der Raum wird dunkel, wischen, eine Deckbox antippen.
2. **MENÜ** auf der Duel Disk (linker Arm) mit dem rechten Zeigefinger drücken (dafür den Arm drehen, die Tasten sitzen unter dem Rand): „Mehrspieler“. Beide drücken dasselbe, die Brillen finden sich von selbst. Das Format des Hosts gilt für beide.
3. Beide Trigger halten (oder Fäuste ballen), aufeinander zugehen und mit beiden Fäusten einschlagen, kurz ruhig bleiben. Das verbindet die Räume; ein neuer Versuch setzt neu. Ersatz: beide berühren dieselben zwei Stellen am Boden.
4. Auseinander gehen (mindestens 1,5 m) und den Platz bestätigen (A oder „Duel!“). Das Feld entsteht genau zwischen euch; bis zum Bestätigen siehst du es als Linien am Boden.

| Aktion | Hände | Controller |
|---|---|---|
| Ziehen | Karte am Deck greifen und herausziehen, oder „Draw“ | A oder „Draw“ |
| Karte nehmen | von oben nach unten durch die Handkarten, sie klebt an der Hand | darauf zeigen, Trigger |
| Karte spielen | von oben nach unten durch die Duel Disk, der Platz ist der, durch den man fährt | Trigger halten und über dem Platz auf der Disk loslassen |
| Setzen, Verteidigung | Handfläche drehen: Zauber und Monster werden gesetzt, Spezialbeschwörungen kommen in Verteidigung | A |
| Tribut | die Karte über das eigene Monster legen; bei zweien kurz über jedes halten, anheben, Platz wählen | ebenso |
| Karte lesen | auf ein Monster oder eine Karte zeigen, mit Daumen + Zeigefinger (oder Faust) greifen: Sie erscheint in der Hand, ein leuchtendes Band führt zu ihrem Platz. Loslassen beendet es. Solange jemand liest, pausiert das Duell für beide | darauf zeigen, Griff-Taste halten |
| Karte des Gegners ansehen | solange man auf seine gerade aktivierte Karte zeigt, wartet das Spiel; er sieht ein großes rotes ! über den Lebenspunkten | ebenso |
| Karte zurück | Hand hängen lassen | B |
| Zeigen und wählen, angreifen | Daumen + Zeigefinger | Trigger |
| Verlauf | Daumen + Mittelfinger | rechten Stick drücken |
| Zurück, nein, weiter | Daumen + Mittelfinger an der Disk-Hand | B |
| Phasen | „Battle Phase“, „Main Phase two“, „End turn“ sagen oder Tasten unter dem Rand der Disk (Arm drehen) | X, Y halten |
| Friedhöfe | auf der Disk antippen; beim Gegner auf ihn zeigen und greifen, oder „Friedhof“ / „Gegner“ | linker Stick; auf den Gegner zeigen, Trigger |
| Pause, bluffen | Hand über den Kopf | Hand über den Kopf |

Starthand und Phasen laufen von allein, gefragt wird man nur, wenn man reagieren kann. Effekte dauern zwei bis drei Sekunden und
halten niemanden auf: Wer weiterspielt, lässt den laufenden Effekt schnell zu Ende kommen. Hände gibt es nur auf der
Quest 3, die PICO 4 hat Controller. Linkshänder und die Platzwahl stellt man in den Einstellungen um. Allein ausprobieren geht mit
„Übungsduell“. Steht unter einer Karte ein Hinweis, erledigt das Spiel ihren Effekt nicht ganz allein; den Rest macht man über
„Von Hand ausführen“.

Auf dem Feld stehen nur Monster, dahinter die gelegten Karten, dazu Effekte wie Spielfeldzauber. Plätze, Stapel und Life Points
zeigt die Duel Disk; Life Points erscheinen am Feld nur kurz, wenn sie sich ändern.

Die Duel Disk ist aus einfachen Körpern nachgebaut, nach „battle city duel disk“ von Kiwis Cant Fly (Printables, CC BY 4.0).
Kartenrahmen, Symbole und Kartenrückseite sind ein eigener, neutraler Entwurf. Eigene Bilder ersetzen sie: siehe `Kartenvorlagen.txt` und `Assets/Importe/LIESMICH.txt`.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `../Duell-Kern` | das Spiel selbst, gemeinsam für Quest und PICO |
| `../Duell-Fertig` | fertige APKs, ZIPs und Anleitung |
| `Assets/Quest` | was nur die Quest braucht: Blick in den Raum, Bau der APK |
| `Assets/Importe` | deine Modelle (siehe LIESMICH dort) |
| `Kartenvorlagen.txt` | so ersetzt du Rahmen, Symbole und Rückseite der Karten |
| `_buildlogs` | Skripte zum Bauen und Testen, dazu die letzten Protokolle |

In Unity gibt es das Menü **Duell**: „APK bauen“, „Modellpaket bauen“, „Selbsttest“, „Spieltest“, „Modellschau“.
