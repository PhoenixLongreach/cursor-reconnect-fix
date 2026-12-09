# Changelog

## 1.0.1

- Update the Thunderstore package description.

## 1.0.0

- Check for a reappearing Windows pointer every 2 seconds instead of every 100 ms while the game is focused.
- Simplify cursor visibility handling and remove debug logging.
- Use `Marshal.SizeOf<T>()` for cursor info and specify ANSI marshalling for Wine detection.

## 0.1.5

Hide the Windows pointer after reconnecting and leave cursor confinement to the game.

## 0.1.4

Skip cursor recovery under Wine and Proton.

## 0.1.3

Initial test build. Restores cursor lock and hides the Windows pointer after a mouse reconnect or KVM switch.
