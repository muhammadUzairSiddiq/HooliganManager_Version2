# Phone Test Guide (Roman Urdu)

Yeh guide aaj raat ke apne phone tests ke liye hai. Sirf **Development build** mein overlay aur log hota hai; release build mein yeh sab nahi hota.

## 1. Dev build install karna

### Android
1. Phone mein **Developer options** on karein, phir **USB debugging** on karein.
2. Build banane ke liye bridge command `build-android-dev` chalayein (unity-lane karega). Result file: `Artifacts/Builds/build-android-dev.txt`. APK yahan milega: `Artifacts/Builds/Android/HooliganDev.apk`.
3. Phone ko USB se jodein aur PC par yeh chalayein:

```powershell
adb install -r Artifacts/Builds/Android/HooliganDev.apk
```

4. Agar `adb` nahi hai, APK file phone mein copy karke wahan se khol lein (Unknown sources allow karna paray ga).

### iPhone / iPad
1. Bridge command `build-ios-xcode` chalayein. Xcode project yahan banta hai: `Artifacts/Builds/iOSXcode`.
2. Yeh folder **Mac** par kholein (Xcode chahiye), **Signing & Capabilities** mein apna Team select karein, phone jodein aur Run dabayein.
3. Windows par sirf Xcode project banta hai, iPhone par install Mac se hota hai.

## 2. Overlay kholna

- Game ke andar **3 ungliyon se ek saath screen par tap** karein. Ek chhota panel khulega. Dobara 3-finger tap se band hota hai.
- Panel mein yeh dikhta hai:
  - **FPS avg** aur **1% low** (sab se ghatiya frames ka FPS), aur frame ms.
  - **CPU main / GPU ms** (agar phone support kare, warna n/a).
  - **Tier** (Low / Mid / High) aur **crowd** kitne log hain.
  - **Mem** (memory) aur **Scenes** (kaun sa area/scene load hai).
  - **Warm-up** (shader tayyari, chalte waqt % dikhata hai).
- Buttons: **Low / Mid / High** (quality tier badlein), **Crowd 50% / 100%**, **Share log**.

## 3. Kya dekhna hai

- **Smoothness:** FPS avg 30 ke qareeb ya us se zyada rahe, aur **1% low** 24 se neeche na jaye. Fight, matchday aur Police shuru karte waqt atakna (hitch) note karein.
- **Garmi / battery:** 10 minute khelne ke baad phone zyada garam ya battery tez khatam to batayein.
- **Tier test:** Low se High tak badal kar dekhein kaun sa tier aap ke phone par theek chalta hai. Crowd 50% se FPS kitna behtar hota hai, yeh bhi dekhein.
- **Memory:** Mem lagataar barhti rahe ya game achanak band ho jaye to note karein kaun si scene thi.
- **Touch:** Camera pan/pinch, tap karna, back button (Android) aur notch wale phone par buttons screen ke kinare se kat to nahi rahe.
- **Background:** Game ko home button se background mein bhejein aur wapas aayein: pause panel aana chahiye aur awaaz wapas aani chahiye.
- **Network band:** Wi-Fi/data band karke game shuru karein; game offline mode mein chalna chahiye, crash nahi.

## 4. Log bhejna

1. Overlay kholein aur **Share log** dabayein.
2. Share menu khulega: WhatsApp, email, Drive jo marzi chunein aur bhej dein. (Log text ke tor par jata hai, aakhri hissa jis mein error aur stack bhi hota hai.)
3. Share na chale to log clipboard mein copy ho jata hai; kisi bhi chat mein paste kar dein.
4. Android par file seedhi bhi nikal sakte hain:

```powershell
adb pull /sdcard/Android/data/com.hooliganstudio.manager.v3/files/hm-log.txt
```

Pichli session ka log `hm-log-prev.txt` mein hota hai (sirf aakhri 2 sessions rakhe jate hain).

Bhejte waqt saath likhein: phone ka model, kaun sa tier, kaun sa area/mode, aur masla kab hua.

## 5. Yaad rakhein

- Yeh sab abhi **tayyar hai magar phone par test nahi hua**; pehli dafa chalane par jo bhi masla aaye, log bhej dein.
- Overlay sirf Development build mein hai. Client wali release build mein nahi hogi.
