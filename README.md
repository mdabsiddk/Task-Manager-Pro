# Task Manager Pro

[![Build](https://github.com/mdabsiddk/Task-Manager-Pro/actions/workflows/build.yml/badge.svg)](https://github.com/mdabsiddk/Task-Manager-Pro/actions/workflows/build.yml)
[![Latest release](https://img.shields.io/github/v/release/mdabsiddk/Task-Manager-Pro?label=version)](https://github.com/mdabsiddk/Task-Manager-Pro/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/mdabsiddk/Task-Manager-Pro/total?label=downloads&color=blue)](https://github.com/mdabsiddk/Task-Manager-Pro/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)
[![Windows 10 | 11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4)](#-যা-যা-লাগবে)

[![Download TaskManagerPro-Setup.exe](https://img.shields.io/badge/⬇_Download-TaskManagerPro--Setup.exe-2ea44f?style=for-the-badge)](https://github.com/mdabsiddk/Task-Manager-Pro/releases/latest/download/TaskManagerPro-Setup.exe)

**সম্পূর্ণ ফ্রি ও ওপেন সোর্স।** কোনো সাবস্ক্রিপশন বা ফি নেই, কখনো লাগবে না।

Windows 11 Task Manager-এর মতো দেখতে একটি টাস্ক ম্যানেজার। এতে প্রতিটি অ্যাপের **CPU, মেমোরি, ডিস্ক ও নেটওয়ার্ক ব্যবহারের সর্বোচ্চ লিমিট** বেঁধে দেওয়া যায়।
লিমিট সেট করে অ্যাপটি বন্ধ করে দিলেও লিমিট চালু থাকে।

![Task Manager Pro](docs/screenshot-dark.png)

> 📘 পূর্ণ ইংরেজি ডকুমেন্টেশন: [docs/README.en.md](docs/README.en.md) · টেকনিক্যাল ডিজাইন: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)

---

## ✅ যা যা লাগবে

- Windows 10 বা 11
- Administrator অনুমতি (ইনস্টলের সময় একবার **Yes** চাপতে হবে)
- আর কিছু ইনস্টল করতে হবে না। .NET Framework Windows-এর সাথেই থাকে।

---

## 📥 ইনস্টল

### পদ্ধতি ১: এক লাইনের PowerShell কমান্ড (প্রস্তাবিত)

**PowerShell** খুলুন। Start-এ `PowerShell` লিখে খুলতে পারেন; Administrator হিসেবে খোলার দরকার নেই। তারপর নিচের কমান্ডটি চালান:

```powershell
irm https://raw.githubusercontent.com/mdabsiddk/Task-Manager-Pro/main/install.ps1 | iex
```

- অনুমতি চাইলে **Yes** দিন।
- কমান্ডটি GitHub থেকে সর্বশেষ ভার্সন ডাউনলোড করে, **SHA-256 checksum দিয়ে যাচাই করে**, তারপর ইনস্টল করে।
- একই কমান্ড আবার চালালে **আপডেট** হয়। আপনার লিমিট ও সেটিংস থেকে যায়।

### পদ্ধতি ২: সরাসরি ইনস্টলার ডাউনলোড

| ফাইল | কীভাবে ব্যবহার করবেন |
|---|---|
| ⬇️ [**TaskManagerPro-Setup.exe**](https://github.com/mdabsiddk/Task-Manager-Pro/releases/latest/download/TaskManagerPro-Setup.exe) | ডাউনলোড করে ডাবল-ক্লিক করুন → **Yes** |
| ⬇️ [**TaskManagerPro.zip**](https://github.com/mdabsiddk/Task-Manager-Pro/releases/latest/download/TaskManagerPro.zip) | Extract করুন → **`install.bat`**-এ ডাবল-ক্লিক → **Yes** |

সব ভার্সন ও checksum পাবেন [Releases](https://github.com/mdabsiddk/Task-Manager-Pro/releases) পেজে।

### ⚠️ ইনস্টলের সময় যে স্ক্রিনগুলো আসবে

| ধাপ | স্ক্রিনে যা দেখবেন | যা করবেন |
|:-:|---|---|
| 1 | ব্রাউজারে: *"isn't commonly downloaded"* | **Keep** |
| 2 | **Windows protected your PC** | **More info** |
| 3 | *App: TaskManagerPro-Setup.exe · Publisher: Unknown publisher* | **Run anyway** |
| 4 | **User Account Control:** *Do you want to allow…?* | **Yes** |
| 5 | কালো উইন্ডোতে `[SUCCESS]` | যেকোনো কী চাপুন |

| ধাপ ২: **More info** চাপুন | ধাপ ৩: **Run anyway** চাপুন |
|:-:|:-:|
| ![Windows protected your PC: More info](docs/images/smartscreen-1.png) | ![Run anyway](docs/images/smartscreen-2.png) |

> **কেন এই সতর্কবার্তা আসে?** নতুন এবং কোড-সাইন ছাড়া (*Unknown publisher*) প্রতিটি অ্যাপেই Windows এটি দেখায়। এটা ভাইরাসের সংকেত নয়।
> সোর্স কোড এখানেই খোলা আছে, আর প্রতিটি ফাইল `SHA256SUMS.txt` দিয়ে যাচাই করা যায়।
> PowerShell কমান্ড দিয়ে ইনস্টল করলে শুধু ধাপ ৪ (**Yes**) আসে।

<a id="smart-app-control"></a>
### 🚫 "An Application Control policy has blocked this file" (Smart App Control)

Windows 11-এর **Smart App Control** চালু থাকলে অ্যাপটি খুলবে না, ইনস্টলও হবে না।

- **কারণ:** প্রোগ্রামটি এখনো **code-signed নয়**। Smart App Control অপরিচিত ও স্বাক্ষরবিহীন প্রোগ্রাম আটকায়। এটি ভাইরাস ধরা পড়া নয়।
- **কোনো একটি অ্যাপের জন্য ছাড় (exception) দেওয়ার উপায় নেই** ([Microsoft FAQ](https://support.microsoft.com/en-us/windows/smart-app-control-frequently-asked-questions-285ea03d-fa88-4d56-882e-6698afdb7003))।
- **আপনার করার মতো:** অ্যাপটি চালাতে হলে Smart App Control বন্ধ করতে হবে। এতে পুরো কম্পিউটারের একটি সুরক্ষা বন্ধ হয়, তাই ভেবে সিদ্ধান্ত নিন। ধাপগুলো নিচে।

#### Smart App Control বন্ধ করার ধাপ (Windows 11)

**আগে দেখে নিন এটা চালু কি না:** Start মেনুতে **Smart App Control** লিখে সার্চ করুন, অথবা PowerShell-এ এই কমান্ড চালান:

```powershell
(Get-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy').VerifiedAndReputablePolicyState
```

`0` মানে বন্ধ (অ্যাপ চলবে), `1` মানে চালু (অ্যাপ আটকাবে), `2` মানে **Evaluation** মোড (Windows এখনো দেখছে; এটাও অপরিচিত অ্যাপ আটকাতে পারে)।

**বন্ধ করতে:**

1. **Start** বাটন চাপুন, তারপর **Settings** (সেটিংস) খুলুন। (শর্টকাট: `Win + I`)
2. বাঁ পাশের মেনু থেকে **Privacy & security** চাপুন।
3. **Windows Security** চাপুন, তারপর **Open Windows Security** বাটন চাপুন। (সরাসরি যেতে চাইলে Start-এ **Windows Security** লিখে সার্চ করুন।)
4. Windows Security-র বাঁ পাশে **App & browser control** চাপুন।
5. **Smart App Control settings** চাপুন। (ডান পাশে **Reputation-based protection** পেজের নিচের দিকে থাকে।)
6. তিনটি অপশন দেখবেন: **On**, **Evaluation**, **Off**। **Off** বেছে নিন।
7. **User Account Control** প্রশ্ন করলে **Yes** চাপুন।
8. এখন আবার ইনস্টল করুন (ওপরের পদ্ধতি ১ বা ২)। কম্পিউটার রিস্টার্ট লাগে না।

> ⚠️ **জেনে রাখুন:** সাধারণত Smart App Control একবার **Off** করলে আর **On** করা যায় না; আবার চালু করতে Windows রিসেট বা নতুন করে ইনস্টল করতে হয়। (Microsoft ভবিষ্যতে এটা বদলাতে পারে। বন্ধ করার আগে একই পেজে আবার চালু করার কোনো অপশন আছে কি না দেখে নিন।)
> বন্ধ করলেও **Microsoft Defender Antivirus ও SmartScreen চালু থাকে**, তাই কম্পিউটার একেবারে অরক্ষিত হয় না। কিন্তু Smart App Control-এর বাড়তি সুরক্ষাটুকু আর থাকে না।
> যাঁরা এটা বন্ধ করতে চান না, তাঁরা অ্যাপের **code-signed** সংস্করণের জন্য অপেক্ষা করতে পারেন। বিনা খরচে স্বাক্ষরের জন্য আবেদন করা আছে (নিচে "Code signing policy" দেখুন)। স্বাক্ষর পাওয়া গেলে Smart App Control বন্ধ করার দরকার হবে না।
- **অ্যাপ ব্লক থাকা অবস্থায় আগের লিমিট সরাতে:** আনইনস্টল করুন। আনইনস্টলার প্রোগ্রাম না চালিয়েই সব লিমিট মুছে দেয়।

### পদ্ধতি ৩: সোর্স কোড থেকে

```powershell
git clone https://github.com/mdabsiddk/Task-Manager-Pro.git
```
```powershell
Start-Process -FilePath ".\Task-Manager-Pro\install.bat" -Verb RunAs -Wait
```

### ইনস্টল হয়েছে কিনা দেখুন

```powershell
Test-Path "$env:ProgramFiles\TaskManagerPro\TaskManagerPro.exe"
```

`True` দেখালে ইনস্টল সফল হয়েছে।

**ইনস্টলার যা করে:**
- `C:\Program Files\TaskManagerPro`-এ কপি করে
- Desktop ও Start menu-তে শর্টকাট বানায়
- **Settings → Apps**-এ এন্ট্রি যোগ করে

---

## 🔄 আপডেট

| | |
|---|---|
| **নিজে থেকে** | সপ্তাহে একবার (ইন্টারনেট থাকলে) GitHub-এ নতুন ভার্সন খোঁজে। **পেলে নিজেই আপডেট হয়, না পেলে কিছুই হয় না।** পিসি বন্ধ থাকলে পরের বার চালু হওয়ার পর খোঁজে। |
| **নিজে চেক করতে** | **••• → Updates → Check for updates now** |
| **নতুন ভার্সন থাকলে** | উইন্ডোর উপরে নীল বার দেখায় → **Update now** |
| **আগে জিজ্ঞেস করুক** | **••• → Updates → Ask before updating** |
| **স্বয়ংক্রিয় আপডেট বন্ধ** | **••• → Updates → Check for updates every week** (টিক তুলে দিন) |

- আপডেট আসে শুধু এই রিপোর [Releases](https://github.com/mdabsiddk/Task-Manager-Pro/releases) থেকে, আর **SHA-256 checksum মিললেই** ইনস্টল হয়।
- আপনার লিমিট ও সেটিংস থেকে যায়।
- আপডেটের সময় আবার অনুমতি চাওয়া হয় না।
- v2.0.x থেকে একবার হাতে আপডেট করতে হবে (উপরের ইনস্টল কমান্ড আবার চালান)। এরপর থেকে নিজে নিজেই আপডেট হবে।

---

## 🖱️ ব্যবহার (সংক্ষেপে)

| কাজ | কীভাবে |
|---|---|
| লিমিট দেওয়া | অ্যাপের সারিতে **Max CPU / Max memory / Max disk / Max network** ঘরে একবার ক্লিক করুন → সংখ্যা লিখুন → **Enter** |
| লিমিট তুলে দেওয়া | ঘরটি খালি করুন, অথবা রাইট-ক্লিক → **Remove limits** |
| সাব-প্রসেস দেখা | অ্যাপের পাশের **›** চিহ্নে ক্লিক করুন |
| প্রসেস বন্ধ করা | সারি সিলেক্ট করে **End task** বা `Delete` |
| সব লিমিট সাময়িক বন্ধ | উপরের **Pause limits** বোতাম |

- **অ্যাপ বন্ধ করলে বা কম্পিউটার রিস্টার্ট করলেও লিমিট চালু থাকে।**
- লিমিট সেট থাকলে ট্রেতে একটি খুব ছোট ইঞ্জিন চলে (কয়েক MB RAM, CPU প্রায় শূন্য)। কোনো লিমিট না থাকলে কিছুই চলে না।
- এটি বন্ধ করতে চাইলে: **••• → Keep limits after closing and restart** (টিক তুলে দিন)।
- **সর্বনিম্ন লিমিটের একটাই নিয়ম:** Enter চাপার সময় অ্যাপটি সব প্রসেস মিলিয়ে মোট যা ব্যবহার করছে, তার **২০%-এর কম** লিমিট সেভ হয় না। এটি শুধু একটি চেক; CPU, মেমোরি, ডিস্ক ও নেটওয়ার্ক, চারটির জন্যই।
- কম লিখে সেভ করতে চাইলে নোটিশে ঠিক সর্বনিম্ন মান দেখায়, যেমন: *The lowest memory limit for Electron is 26 MB (20% of what it uses now).*
- **সব নোটিশ** স্ক্রিনের নিচে ডান কোণে একটি কার্ডে দেখায়। আইকনের চারপাশের গোল দাগটি দেখায় কার্ডটি আর কতক্ষণ থাকবে (৩ সেকেন্ড; মাউস রাখলে থেমে থাকে)। **✕** চাপলে সাথে সাথে বন্ধ হয়।

---

## 🧭 পেজগুলো (Windows 11 Task Manager-এর মতো)

বাঁ পাশের মেনু থেকে পেজ বদলান। প্রতিটি পেজ Windows Task Manager যে API ব্যবহার করে, সেটিই ব্যবহার করে। পেজ খোলা না থাকলে সেটি কিছুই চালায় না।

| পেজ | কী দেখায় / করে |
|---|---|
| **Processes** | অ্যাপ ও প্রসেস, লিমিট দেওয়া (আগের মতোই) |
| **Performance** | CPU, Memory, Disk, Network ও GPU-র ৬০ সেকেন্ডের গ্রাফ ও বিস্তারিত সংখ্যা |
| **Startup apps** | কম্পিউটার চালু হলে কী কী খোলে; একটি সুইচে **Enable/Disable** (কিছু মোছা হয় না) |
| **Users** | কোন কোন ইউজার সাইন-ইন আছেন ও তাঁদের মোট ব্যবহার; **Disconnect** ও **Sign out** |
| **Details** | প্রতিটি প্রসেস এক লাইনে: PID, ইউজার, CPU, মেমোরি; **End task**, **Set priority** |
| **Services** | Windows সার্ভিসের তালিকা; **Start / Stop / Restart** |
| **Cleaner** | ওপরে ট্যাব-বার: **Temp files** (ডিফল্টে খোলা), **Cache**, **Windows Update**, **System files**, **Recycle Bin**। যে ট্যাব খুলবেন, তার আইটেম আকারসহ নিচে দেখায়; টিক দিয়ে নিচের **লাল Clean বোতাম** চাপলে (কত খালি হবে তা লেখা থাকে) নিশ্চিতকরণ চায়। **Windows Disk Cleanup** বোতামে Windows-এর নিজস্ব টুল খোলে |
| **Settings** | অ্যাপের সব সেটিংস এক পেজে (লিমিট, থিম, আপডেট স্পিড, সবসময় ওপরে, আপডেট, ডেটা ফোল্ডার) এবং **Make Windows lighter**: পাওয়ার প্ল্যান, ট্রান্সপারেন্সি ইফেক্ট, অ্যানিমেশন ইফেক্ট, হাইবারনেশন ফাইল। প্রতিটি Windows-এর নিজস্ব পদ্ধতিতে বদলায় এবং যেকোনো সময় ফেরানো যায় |

**Temp ও Cache কত দিন আগে ব্যবহার হয়েছে তা অনুযায়ী ভাগ করা** (৭+ দিন, ২-৭ দিন, শেষ ২ দিন), সাথে **Risk** কলাম: ৭ দিনের অব্যবহৃত (Safe) টিক দেওয়া থাকে; শেষ ২ দিনের ফাইল (High: সম্ভবত চালু প্রোগ্রাম ব্যবহার করছে) টিক দেওয়া থাকে না, বেছে নিলে নিশ্চিতকরণে সতর্কতা আসে। **Cleaner নিরাপদ:** খুললে কিছুই মোছে না, আর শুধু খোলা ট্যাবটি মাপে। Recycle Bin-এর জন্য Windows-এর নিজস্ব API ব্যবহার করে। এ ছাড়া Windows নিজে Disk Cleanup-এ যে পরিষ্কারকারীগুলো চালায় (Delivery Optimization, Thumbnails, Update Cleanup ইত্যাদি), সেগুলোকেই সেই একই COM ইন্টারফেসে (`IEmptyVolumeCache`) চালায়; বাকিগুলোর জন্য শুধু সেই ফোল্ডার যেগুলো Windows-ও পরিষ্কার করে। মোছার আগে সব কিছু আকারসহ তালিকায় দেখায় এবং আপনার নিশ্চিতকরণ নেয়। ব্যবহারে থাকা ফাইল ছোঁয় না, লিংক/জাংশনের ভেতরে ঢোকে না, Temp ফোল্ডারের শুধু সেই ফাইল মোছে যা ৭ দিন ব্যবহার হয়নি (Windows-এর নিজের নিয়ম)। Windows-এর নিজস্ব আইটেমগুলো ডিফল্টে টিক দেওয়া থাকে না; Downloads ফোল্ডার তালিকায় আসেই না। ব্রাউজারের শুধু ক্যাশ যায়; পাসওয়ার্ড, হিস্ট্রি ও কুকি থাকে। Recycle Bin ডিফল্টে টিক দেওয়া থাকে না।

*এখনো নেই:* Task Manager-এর **App history** (Windows এর জন্য কোনো পাবলিক API দেয় না) ও Startup impact (Windows এটি বুটের সময় মাপে)।

## ⚙️ এটি কীভাবে কাজ করে (সহজ ভাষায়)

Task Manager Pro নিজে পাহারা দিয়ে বসে থাকে না। আপনি যে লিমিট দেন, সেটি এটি **Windows-কেই বুঝিয়ে দেয়**। এরপর Windows নিজেই অ্যাপটিকে সেই সীমার মধ্যে রাখে। তাই উইন্ডো বন্ধ করে দিলেও লিমিট কাজ করতে থাকে।

```mermaid
flowchart LR
    A["আপনি লিমিট দিলেন<br>যেমন Chrome: CPU 30%"] --> B["Task Manager Pro<br>নিয়মটি সিল করে সংরক্ষণ করে"]
    B --> C["Windows-কে নিয়মটি<br>বুঝিয়ে দেয়"]
    C --> D["আপনি উইন্ডো<br>বন্ধ করলেন"]
    D --> E["Windows নিজেই<br>লিমিট মেনে চলায়"]
```

### ১. দেখা: কোন অ্যাপ কতটা ব্যবহার করছে

- Windows-এর কাছ থেকে **একবারেই সব প্রসেসের হিসাব** নেয়: CPU, মেমোরি ও ডিস্ক। নেটওয়ার্কের হিসাব আসে Windows-এর নিজস্ব ইভেন্ট থেকে।
- একই অ্যাপের সব প্রসেস (যেমন Chrome-এর অনেকগুলো ট্যাব-প্রসেস) **একটি অ্যাপ হিসেবে একসাথে** দেখায়, ঠিক Windows Task Manager-এর মতো।
- **প্রতিটি অ্যাপের নাম ও আইকন** Windows Task Manager-এর মতো করেই খুঁজে নেয়:
  - সাধারণ অ্যাপ: প্রোগ্রাম ফাইলের ভেতরের আইকন ও নাম।
  - Microsoft Store-এর অ্যাপ (WhatsApp, Photos, Settings ইত্যাদি): Start menu-তে যে নাম ও লোগো দেখায়, সেটাই।
  - সুরক্ষিত প্রসেস (যেমন Microsoft Defender): এগুলো খোলা যায় না, তবুও Windows-এর কাছ থেকে ফাইলের ঠিকানা জেনে আইকন বের করে।
- লিমিট দিলে সেটি **পুরো অ্যাপে** কাজ করে, তার সব সাব-প্রসেস সহ।

### ২. লিমিট: কোনটা কীভাবে আটকানো হয়

| জিনিস | যা করা হয় | সহজ কথায় ফলাফল |
|---|---|---|
| **CPU** | অ্যাপটিকে Windows-এর একটি "বাক্সে" (Job Object) রেখে সর্বোচ্চ % বেঁধে দেওয়া হয় | অ্যাপ যত চেষ্টাই করুক, ঠিক করা ভাগের বেশি CPU পাবে না |
| **মেমোরি** | লিমিট শুধু অ্যাপের **মোট** ব্যবহারের ওপর; কোনো প্রসেসের ওপর আলাদা বাধা বসে না | লিমিটের নিচে অ্যাপ Windows-এর নিজের নিয়মে চলে, একটি প্রসেস পুরো লিমিট ব্যবহার করতে পারে। মোট লিমিট ছাড়ালে বাড়তি অংশ Windows সরিয়ে রাখে; অ্যাপ বন্ধ হয় না |
| **ডিস্ক** | অ্যাপের ডিস্ক-অগ্রাধিকার কমানো হয় | অন্য অ্যাপ আগে ডিস্ক পায়। সীমা ছাড়ালে অ্যাপটি আরও পিছনে চলে যায় |
| **নেটওয়ার্ক** | Windows-এর নেটওয়ার্ক নিয়ম (QoS) বানানো হয় | আপলোডের গতি সীমার মধ্যে থাকে (ডাউনলোড Windows আটকাতে পারে না) |

**মেমোরি লিমিট কীভাবে কাজ করে:** Chrome-এর মতো অ্যাপ অনেকগুলো প্রসেস চালায়। লিমিট (যেমন ১০০০ MB) পুরো অ্যাপের মোটের ওপর, কোনো প্রসেসের ওপর নয়।
- কোনো প্রসেসের ওপর আলাদা সীমা বসে না। Windows প্রসেসগুলোকে নিজের নিয়মেই চালায়, আর দরকার হলে একটি প্রসেসই পুরো ১০০০ MB ব্যবহার করতে পারে।
- Task Manager Pro শুধু অ্যাপের **মোট** ব্যবহার দেখে (উইন্ডো খোলা থাকলে প্রতিবার, বন্ধ থাকলে ৫ সেকেন্ড পরপর)।
- মোট লিমিটের ওপরে গেলে প্রতিটি প্রসেস থেকে সমান অনুপাতে (যেমন ৪০% করে) অব্যবহৃত অংশ সরিয়ে নেওয়া হয়, যাতে মোট লিমিটের একটু নিচে (৯৫%) ফিরে আসে। এরপর কোনো বাধা থাকে না; যে অংশ প্রসেসের দরকার, সে নিজেই ফিরিয়ে নেয়।

### ৩. উইন্ডো বন্ধ করলেও লিমিট কেন থাকে

- উপরের নিয়মগুলো থাকে **Windows-এর ভেতরে, অ্যাপের গায়ে লাগানো অবস্থায়**। উইন্ডো বন্ধ করলে Task Manager Pro পুরোপুরি বন্ধ হয়ে যায়, কিন্তু নিয়ম থেকে যায়।
- **পরে নতুন করে খোলা অ্যাপ:** Windows অ্যাপটি চালু হওয়ার মুহূর্তেই কম অগ্রাধিকার দেয়, আর নেটওয়ার্ক নিয়ম সবসময় চালু থাকে।
- **হুবহু CPU ও মেমোরি লিমিটের জন্য** লিমিট সেট থাকলে একটি খুব ছোট ইঞ্জিন চলে:
  - এটি মাত্র ০.২–৩.৫ MB RAM নেয়।
  - এটি বারবার কিছু চেক করে না। কোনো অ্যাপ চালু হলে Windows এটিকে জানায়, আর এক সেকেন্ডেরও কম সময়ে লিমিট বসে যায়।
  - কোনো লিমিট না থাকলে ইঞ্জিন চলে না; শেষ লিমিটটি তুলে দিলে নিজেই বন্ধ হয়ে যায়।

### কম্পিউটার রিস্টার্ট করলে কী হয়

- রিস্টার্টে সব অ্যাপ নতুন করে চালু হয়, তাই অ্যাপের গায়ে লাগানো লিমিট মুছে যায়।
- সাইন-ইন করার সাথে সাথে Windows নিজেই ইঞ্জিনটি চালু করে (কোনো অনুমতি চাওয়া ছাড়া)। ইঞ্জিন চালু থাকা অ্যাপ আর পরে খোলা সব অ্যাপে আবার লিমিট বসিয়ে দেয়।
- পরীক্ষায় দেখা গেছে: ২০% CPU লিমিট দেওয়া অ্যাপ রিস্টার্টের পরেও ২২% এর মধ্যে ছিল; ইঞ্জিন ছাড়া একই অ্যাপ ৯৬% নিচ্ছিল।

### ৪. যাতে কোনো ক্ষতি না হয়

- **সর্বনিম্ন সীমা:** অ্যাপের মোট ব্যবহারের ২০%-এর কম লিমিট সেভ হয় না, যাতে অ্যাপ চালু হতে পারে।
- **বাইরের কেউ লিমিট বদলাতে পারে না:** লিমিট ফাইল সিল করা থাকে, আর সেটিংস ফোল্ডার শুধু Administrator বদলাতে পারে (বিস্তারিত: [নিরাপত্তা](#️-নিরাপত্তা))।
- **সব কিছু ফেরানো যায়:** কোনো ড্রাইভার বসানো হয় না, কোনো অ্যাপ জোর করে থামানো হয় না। লিমিট তুলে দিলে বা **Pause limits** চাপলে অ্যাপ আগের মতো হয়ে যায়।

### ৫. কোথায় কী থাকে

| জিনিস | জায়গা |
|---|---|
| প্রোগ্রাম (একটিই ফাইল) | `C:\Program Files\TaskManagerPro\TaskManagerPro.exe` |
| লিমিট ও সেটিংস | `C:\ProgramData\TaskManagerPro\` |
| সাইন-ইনে চালু হওয়া ও সাপ্তাহিক আপডেট | Windows **Task Scheduler** (*TaskManagerPro*, *TaskManagerPro Update*) |

---

## 🗑️ আনইনস্টল

### পদ্ধতি ১: Windows Settings

**Settings → Apps → Installed apps → Task Manager Pro → Uninstall**

### পদ্ধতি ২: এক লাইনের PowerShell কমান্ড

```powershell
irm https://raw.githubusercontent.com/mdabsiddk/Task-Manager-Pro/main/uninstall.ps1 | iex
```

অথবা ইনস্টল করা ফোল্ডার থেকে সরাসরি:

```powershell
Start-Process -FilePath "$env:ProgramFiles\TaskManagerPro\uninstall.bat" -Verb RunAs -Wait
```

**আনইনস্টলার যা করে:**
- সব অ্যাপ আগের স্বাভাবিক অবস্থায় ফিরিয়ে দেয়
- সব লিমিট, শর্টকাট ও প্রোগ্রাম ফাইল মুছে ফেলে
- সাপ্তাহিক আপডেট চেকও বন্ধ করে দেয়
- **সেভ করা লিমিট রাখবেন কিনা** জিজ্ঞেস করে: রাখতে **N**, মুছতে **Y** চাপুন

মুছে গেছে কিনা দেখতে:

```powershell
Test-Path "$env:ProgramFiles\TaskManagerPro"
```

`False` দেখালে আনইনস্টল সম্পূর্ণ হয়েছে।

---

## 🚨 জরুরি অবস্থা: সব অ্যাপ এক ক্লিকে স্বাভাবিক করুন

লিমিটের কারণে কোনো অ্যাপ ঠিকমতো না চললে Task Manager Pro খুলে উপরের **Pause limits** বোতাম চাপুন।

উইন্ডো খোলা না গেলে PowerShell-এ:

```powershell
& "$env:ProgramFiles\TaskManagerPro\TaskManagerPro.exe" --restore-all
```

এতে সব অ্যাপ সাথে সাথে স্বাভাবিক হয় এবং লিমিট বিরতিতে চলে যায়। আপনার লিমিটগুলো মুছে যায় না। পরে **Resume limits** চাপলে আবার চালু হবে।

---

## ⌨️ দরকারি কমান্ড

| কাজ | PowerShell কমান্ড |
|---|---|
| অ্যাপ খোলা | `& "$env:ProgramFiles\TaskManagerPro\TaskManagerPro.exe"` |
| Task Manager Pro বন্ধ (উইন্ডো + ইঞ্জিন; লিমিট থেকে যাবে) | `& "$env:ProgramFiles\TaskManagerPro\TaskManagerPro.exe" --exit` |
| সব অ্যাপ স্বাভাবিক + লিমিট বিরতি | `& "$env:ProgramFiles\TaskManagerPro\TaskManagerPro.exe" --restore-all` |
| শুধু বিল্ড (ডেভেলপারদের জন্য) | `Start-Process ".\build.bat" -Wait` |
| রিলিজ ফাইল বানানো (Setup.exe + zip) | `powershell -ExecutionPolicy Bypass -File .\tools\make-release.ps1` |

---

## 🛡️ নিরাপত্তা

- **Windows-এর গুরুত্বপূর্ণ প্রসেসে** (Explorer, svchost ইত্যাদি) লিমিট দেওয়া যায় না।
- **সেটিংস ফোল্ডার** (`C:\ProgramData\TaskManagerPro`) শুধু Administrator পরিবর্তন করতে পারে।
- **লিমিট ফাইল সিল করা থাকে।** অন্য কোনো প্রোগ্রাম বদলালে লিমিট প্রয়োগ হয় না। তখন উপরে একটি **হলুদ বার** দেখায়, আর আপনি **Review limits** চেপে নিশ্চিত না করা পর্যন্ত কিছু হয় না।

---

## ❓ সমস্যা ও সমাধান

| সমস্যা | সমাধান |
|---|---|
| খোলার সময় অনুমতি চায় | স্বাভাবিক। অন্য অ্যাপ নিয়ন্ত্রণ করতে Administrator অনুমতি লাগে |
| আরও কম লিমিট দেওয়া যাচ্ছে না | অ্যাপের সর্বনিম্ন সীমার নিচে দেওয়া যায় না। ঘরে ক্লিক করলে সর্বনিম্ন মান দেখায় |
| হলুদ বার দেখাচ্ছে | লিমিট ফাইল বাইরে থেকে বদলানো হয়েছে। **Review limits** চেপে দেখে নিন |
| ডাউনলোডে নেটওয়ার্ক লিমিট কাজ করে না | Windows শুধু আপলোড (outgoing) গতি নিয়ন্ত্রণ করতে পারে |
| কোনো এরর হয়েছে | Administrator হিসেবে `C:\ProgramData\TaskManagerPro\error.log` ফাইলটি দেখুন |

---

## 🚀 নতুন ভার্সন প্রকাশ (মেইনটেইনারদের জন্য)

ভার্সন নম্বর থাকে **শুধু একটি জায়গায়: রুট ফোল্ডারের [`VERSION`](VERSION) ফাইলে।** সফটওয়্যার (About, ট্রে, আপডেট), Setup.exe, *Installed apps*, GitHub Release ও README-র ব্যাজ সবাই এখান থেকেই ভার্সন নেয়।

1. নতুন ভার্সন সেট করুন (এতে `CHANGELOG.md`-এ একটি শিরোনামও যোগ হয়):
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\tools\set-version.ps1 2.3.0
   ```
2. `CHANGELOG.md`-এ কী কী বদলেছে লিখুন।
3. কমিট করে `main`-এ পুশ করুন। **GitHub Actions** নিজে থেকেই `v2.3.0` ট্যাগ বানিয়ে `TaskManagerPro-Setup.exe`, `TaskManagerPro.zip` ও `SHA256SUMS.txt` সহ নতুন Release প্রকাশ করবে। এরপর ইনস্টল করা সব কপি সাপ্তাহিক চেকে নিজে নিজেই আপডেট হয়ে যাবে।

---

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/).

> **Status:** the application was submitted to SignPath Foundation on 2026-12-08 and awaits review; **current releases are not signed yet.**

- **Committers, reviewers and approvers:** [Md. Abu Bakar (@mdabsiddk)](https://github.com/mdabsiddk). Changes from others are reviewed before merging; every signing request is approved by hand.
- **Builds:** release files are built from this repository by [GitHub Actions](.github/workflows/release.yml).
- **Privacy policy:** [PRIVACY.md](PRIVACY.md). The only automatic connection is the weekly update check to GitHub, which can be turned off.

**What the installer changes on your PC:** program files in `Program Files`, Desktop and Start menu shortcuts, an *Installed apps* entry, scheduled tasks (at sign-in with administrator rights, and the weekly update check), a settings folder in `ProgramData`; and, only for apps you limit, their priority values in the registry (*Image File Execution Options*) and Windows network (QoS) policies. [Uninstalling](#-আনইনস্টল) removes them.

---

## 📄 লাইসেন্স

**[MIT License](LICENSE).** Task Manager Pro সবার জন্য **সম্পূর্ণ ফ্রি**:
- কোনো সাবস্ক্রিপশন, ফি বা লুকানো খরচ নেই।
- ব্যক্তিগত ও বাণিজ্যিক যেকোনো কাজে ব্যবহার করা যাবে।
- সোর্স কোড পরিবর্তন করে নিজের মতো করে নেওয়া এবং অন্যকে দেওয়া যাবে। শুধু লাইসেন্স ও কপিরাইট নোটিশটি রেখে দিতে হবে।
- সফটওয়্যারটি "যেমন আছে" (as is) দেওয়া হচ্ছে, কোনো ওয়ারেন্টি ছাড়া।

---

## 👨‍💻 ডেভেলপার

**Md. Abu Bakar**

| | |
|---|---|
| 🌐 ওয়েবসাইট | [mdabsiddk.dev](https://mdabsiddk.dev/) |
| ✉️ ইমেইল | [mdabsiddk@gmail.com](mailto:mdabsiddk@gmail.com) |
| 🐙 GitHub | [github.com/mdabsiddk](https://github.com/mdabsiddk) |
| 💼 LinkedIn | [linkedin.com/in/absiddk](https://www.linkedin.com/in/absiddk/) |
| 📘 Facebook | [facebook.com/mdabubakarpage](https://www.facebook.com/mdabubakarpage/) |

অ্যাপের ভেতরেও **••• → About Task Manager Pro**-এ এই তথ্যগুলো দেখা যায়।

<img src="docs/images/about-dark.png" alt="About Task Manager Pro" width="420">

