# Keep Simple's Enhanced Unity Plug-Ins for Apple Platforms


## Overview
The [Apple Unity Plug-Ins project](https://github.com/apple/unityplugins) exposes a selection of Apple platform frameworks to Unity developers. It is well maintained and updated regularly by Apple, but only available to build from source. It also currently has some gaps and rough edges when being added into Unity projects targeting multiple platforms (like Windows or Android).

This [Keep Simple](https://keepsimple.net) fork (maintained by a former member of the engineering team that open-sourced and shipped the original project) is the source backing the free-to-use ["Enhanced Plug-Ins for Apple Platforms"](https://assetstore.unity.com/packages/slug/436524) asset on the Unity Asset Store. This repository keeps up-to-date with Apple's origin project, adds a few additional useful plugins and samples, and makes the plugins simpler to use in Unity projects which target multiple platforms from their single code-base. If you like what you're using, [buy me a coffee](https://ko-fi.com/natbro).

The easiest way to use these plugins is to simply add them to your project using the [Unity Asset Store](https://assetstore.unity.com). They are free, they come with terrific samples, and they have plenty of documentation.

To get started integrating these plug-ins into your Unity projects, your best bet is to search for them in the Unity Asset Store. If you want to build those exact same versions from source, feel free to checkout this project to your Mac running a recent version of macOS with a recent Xcode installation. Then from your terminal run `python3 build.py` and use the `.tgz` packages in the `Build/` directory. For a more detailed walkthrough, please check out the [Quick Start Guide](Documentation/Quickstart.md), which also includes introductions to each plug-in.

| [Home](README.md) | [Feedback](Documentation/Feedback.md) | [Quick Start Guide](Documentation/Quickstart.md) | [Build Script](Documentation/BuildScript.md) | [Redistribution](Documentation/Redistribution.md) |
| :---: | :---: | :---: | :---: | :---: |

| Plug-In | Description |
| :------ | :---------- |
| Apple.Core | Provides integrated build post process management and Editor UI.<br/>**Note:** Apple.Core is a dependency of all Apple Unity plug-ins.|
| Apple.Accessibility | Provides Apple's accessibility to Unity developers allowing adding supports to Apple's built-in assistive technologies such as VoiceOver.|
| Apple.BackgroundAssets | Exposes Apple’s Background Assets framework to Unity developers, enabling out-of-band delivery of asset packs from Apple or third-party servers. The plug-in also automatically configures generated Xcode projects with a downloader extension and everything else that’s necessary to use Background Assets. |
| Apple.CoreHaptics | Brings Apple's Core Haptics framework to Unity developers, enabling for customizable haptic patterns and in-depth playback control on supported devices. This Plug-In also includes UIKit's UIFeedbackGenerator API.|
| Apple.GameController | Exposes Apple's GameController framework to Unity developers allowing for rich controller features in macOS, iOS, and tvOS apps. |
| Apple.GameKit | Allows Unity developers to easily integrate GameKit features such as leaderboards, achievements, and match making. |
| Apple.PHASE | The PHASE plug-in allows Unity developers to take full advantage of Apple's new geometry and material aware spatial audio system. |
| Apple.SpatialController | Exposes Apple's AccessoryTracking and GameController frameworks to Unity developers on visionOS allowing for spatial controller features in visionOS apps. Requires visionOS 26.0 |
| Apple.StoreKit | Exposes Apple's StoreKit 2 framework to Unity developers, enabling in-app purchases, subscriptions, and transaction management with modern async/await patterns. |

## Minimum Supported OS Versions

The version a plug-in's native library will load on. A game targeting this version or later can ship with the plug-in.

| OS | Version |
| :- | :------ |
| iOS | 15.0 |
| macOS | 12.0 |
| tvOS | 15.0 |
| visionOS | 1.0 |
| watchOS | not supported |

Two plug-ins require more, because the frameworks they wrap do:

| Plug-in | Requires |
| :------ | :------- |
| Apple.PHASE | tvOS 17.6 |
| Apple.SpatialController | visionOS 26.0 |

**This is a floor, not a feature list.** Individual APIs became available at different OS versions, and the plug-ins
check for them at runtime rather than at compile time — see `Apple.Core`'s `Availability` class and the `Introduced`
attributes throughout. A game running on the minimum version above gets a working plug-in, with the newer APIs
reporting unavailable rather than crashing. That is what lets the floor stay low: raising it would not make anything
work better, it would only stop the libraries loading on older devices.

These minimums are defined once per plug-in, in its `.xcconfig` under `plug-ins/<name>/Native/`, and that is the only
place to change them. A deployment target left undefined does not mean "no minimum" — it falls back to the SDK
default, which is whatever the installed Xcode's newest OS is.

Building the native libraries requires Xcode 15.0 or later for the SDKs, and Xcode 27 or later will not build a
deployment target below iOS 15.0, tvOS 15.0 or macOS 12.0.

## Debug Symbols

Each plug-in ships a `.dSYM` beside its native library, and the build step copies it into the archive when you build
for distribution. That is what makes plug-in frames appear as function names in crash reports rather than as raw
addresses, and it is why uploading to App Store Connect does not warn that a dSYM is missing for the framework.

Debug symbols never enter the app bundle. The `.ipa` you upload is the same size with or without them; they live in
the `.xcarchive` only, so the cost is local disk and upload time, not download size for players.

They are the larger part of each package for the same reason — the libraries themselves are stripped, so most of the
symbol information is in the dSYM rather than in the binary. If you do not want them, deleting the `.dSYM` folders
from `NativeLibraries~` after installing the package is enough; the build step copies whatever is there. Expect App
Store Connect to warn about the missing symbols if you do.

## Leaving Feedback
Leave an issue for the community or see the [Feedback](Documentation/Feedback.md) documentation for more information.
