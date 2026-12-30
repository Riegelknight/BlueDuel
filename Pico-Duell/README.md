# Pico-Duell

Das gleiche Spiel wie `Quest-Duell` für die PICO 4 (Android 10, Unity 2022.3.62f3), aufgebaut wie `PicoFPV`.
Bedienung: siehe `../Quest-Duell/README.md`. Fertige Dateien und Anleitung: `../Duell-Fertig`.

- Das Spiel selbst liegt in `../Duell-Kern` und wird von beiden Projekten benutzt. Änderungen dort gelten für beide.
- `Assets/Pico` enthält nur, was die PICO anders macht: Blick in den Raum über PICOs SDK, Bau der APK.
- `Packages/com.unity.xr.picoxr` ist eine Kopie des PICO-SDK 3.0.4 aus deinem Download-Ordner, ohne die Teile für Konto,
  Online-Dienste und Firmengeräte.
- `Assets/Importe` ist eine Kopie deiner Modelle. Neue Modelle in beide Projekte legen und in beiden „Duell > Modellpaket bauen“
  wählen: Ein Paket aus Unity 6 kann die PICO-Fassung nicht lesen. Hier gehen .fbx und .obj.
