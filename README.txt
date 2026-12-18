JETPACK ROOKIES: ANDROID APP AND WEB VERSION (1.1.0: adds Gun Game mode and the Rookie Pass)
===================================================

What's in this folder
---------------------
android/                    The Android app project: game, logo, app name, rewarded ads and hotspot multiplayer.
web/                        An installable web version (works in Chrome, can be added to the home screen).
store/                      Google Play graphics: 512 x 512 icon and the 1024 x 500 feature graphic.
JetpackRookies-logo.png     The app logo, 1024 x 1024.
STORE-LISTING.txt           Ready-to-paste Google Play text.
PRIVACY-POLICY.txt          A privacy policy to fill in and publish (Google Play requires one for apps with ads).


STEP 1: GET THE TEST APP (.apk) FOR FREE USING GITHUB  (about 10 minutes)
--------------------------------------------------------------------------
GitHub builds the app for you on its computers.

 1. Sign in at github.com (or make a free account).
 2. Press "+" at the top, then "New repository". Name it "jetpack-rookies" and press "Create repository".
 3. Press "uploading an existing file". Drag in EVERYTHING inside the "android" folder:
    the "app" folder, build.gradle, settings.gradle and gradle.properties. Press "Commit changes".
 4. The build recipe sits in a hidden folder that drag-and-drop often skips, so add it by hand:
    "Add file" > "Create new file". For the file name, type exactly:
        .github/workflows/build-apk.yml
    Open android/.github/workflows/build-apk.yml from this folder in a text editor, copy all of it,
    paste it into the big box, and press "Commit changes".
 5. Open the "Actions" tab. "Build Jetpack Rookies" starts by itself and takes about 5 to 8 minutes.
    (If GitHub asks, press "I understand my workflows, go ahead and enable them".)
 6. When it shows a green tick, open your repository ON YOUR PHONE (github.com/<your-name>/jetpack-rookies),
    tap "Releases" > "Jetpack Rookies - latest build" > JetpackRookies.apk.
    Open the downloaded file and allow "Install unknown apps" for your browser when Android asks.
    Every time you upload a change, GitHub rebuilds it and replaces that download.

The app works offline (the 3D engine is packed inside). Ads need internet.
The test app shows Google's TEST ads, which is correct: never tap your own real ads.


STEP 2: SWITCH ON REAL ADS (to earn money)
------------------------------------------
 1. Make a free AdMob account at admob.google.com and add an Android app called "Jetpack Rookies".
 2. Create one "Rewarded" ad unit. AdMob gives you two IDs:
       App ID      looks like  ca-app-pub-1234567890123456~1234567890
       Ad unit ID  looks like  ca-app-pub-1234567890123456/1234567890
 3. In android/app/build.gradle replace the two test IDs (the lines marked "Replace with YOUR AdMob IDs").
 4. In AdMob, set up "Privacy & messaging" > GDPR message so players in Europe and the UK are asked for consent.
 5. Upload the changed file to GitHub. A new app builds automatically.

Where ads appear (players choose to watch; there are no forced ads):
 - After a match: "Watch ad: double coins".
 - In the Shop: "Free coins" (+75), at most once every 4 hours.


STEP 3: PUBLISH ON GOOGLE PLAY
------------------------------
 1. Pay the one-time $25 Google Play developer fee at play.google.com/console.
 2. Make a signing key ONCE and keep it safe forever (losing it means you can never update the app).
    On a PC with Java installed, run:
       keytool -genkey -v -keystore jetpack-rookies.keystore -alias rookies -keyalg RSA -keysize 2048 -validity 10000
 3. In your GitHub repository: Settings > Secrets and variables > Actions > "New repository secret". Add four:
       JR_KEYSTORE_BASE64     the keystore file turned into text
                              (Windows PowerShell:  [Convert]::ToBase64String([IO.File]::ReadAllBytes("jetpack-rookies.keystore")) )
       JR_KEYSTORE_PASSWORD   the keystore password you chose
       JR_KEY_ALIAS           rookies
       JR_KEY_PASSWORD        the key password you chose
 4. Run the build again (Actions > Build Jetpack Rookies > Run workflow). You now also get
    "JetpackRookies-play-bundle" containing JetpackRookies.aab: that is the file Google Play wants.
 5. In Play Console create the app, paste the text from STORE-LISTING.txt, upload the graphics from store/,
    add screenshots from your phone (at least 2, landscape), publish the privacy policy and paste its link,
    fill in the content rating form (cartoon violence) and Data safety form (ads: device identifiers),
    then upload JetpackRookies.aab to "Internal testing" first, then "Production".
 6. For every update: raise versionCode (1, 2, 3...) and versionName in android/app/build.gradle.

New personal developer accounts must run a closed test with at least 12 testers for 14 days
before they can publish to everyone. Invite friends early.


PLAYING TOGETHER ON A HOTSPOT (no internet needed, app only)
------------------------------------------------------------
 1. The host turns on their phone's hotspot. Friends connect to it in Wi-Fi settings.
 2. Everyone opens Jetpack Rookies and presses "Play with friends".
 3. The host presses "Host on this phone". Friends type the address shown and press "Join host".
 4. The host chooses the mode and presses "Start match".


WEB VERSION (no hotspot play)
-----------------------------
 1. Go to app.netlify.com/drop and drag the "web" folder onto the page.
 2. Open the link on your phone in Chrome, then menu (three dots) > "Install app".


WHAT EACH PART IS MADE FROM (for copyright)
-------------------------------------------
 - Game code: written for you (Skyclash engine plus the Jetpack Rookies additions).
 - Trooper soldier model, all sound effects, app icon and feature graphic: generated with Higgsfield AI
   on your account. Higgsfield's terms say they do not claim ownership of outputs and do not restrict
   commercial use; no credit is required.
 - FRONTLINE ZERO ROOKIE model and its animation script: supplied by you. Only publish it if you made it
   or have the right to use it commercially.
 - three.js 3D engine: MIT licence (free for commercial use; the licence notice is inside three.min.js).
 - Fonts Russo One and Rubik (Google Fonts): SIL Open Font Licence (free for commercial use).
 - Music: generated by the game's own code.
 - Online room-code play: PeerJS library (MIT licence) and its free public connection server.
 - Name "Jetpack Rookies": no game with this exact name turned up in a web search on 17 Dec 2026.
   Search Google Play and the App Store once more before you publish, and consider registering it.
This is a practical checklist, not legal advice.
