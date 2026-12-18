Unity 6.7 (URP) version of Jetpack Rookies.
Copy Assets/JetpackRookies into a Universal 3D project, use manifest.json as Packages/manifest.json,
then run the menu Jetpack Rookies > Build ALL Arenas and press Play.
Third-party CC0 assets: see Assets/JetpackRookies/CREDITS.txt

Online multiplayer (Unity 6.7):
- Packages: Multiplayer Services 2.5.1, Netcode for GameObjects 3.3.1 (manifest.json lists them).
- Copy NetcodeConfig.asset to Assets/ (Unity Netcode automatic bootstrap = disabled; NGO 3 needs this).
- The project must be linked to a Unity Cloud project (Edit > Project Settings > Services).
- In game: lobby > PLAY ONLINE > Quick Match / Host a private room / Join with a code.
