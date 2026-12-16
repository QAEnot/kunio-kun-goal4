# E25.z notes: A skips the intro

- `godot/Scripts/Ui/Screens/IntroScreen.cs`: `Handle` takes Start or A. A on the logo jumps to the monk's story page; A on the story
  page (from `StoryShown` to `StoryTimeout`) fades it out, then the main menu opens (E25.y). The short moment while the story page
  opens (`StoryOpen`..`StoryShown`) ignores both, as before. In menus Space is A (E25.x), so Space skips too.
- The flow smoke's pilot presses A first on the story page: it now starts the fade-out with A instead of Start (same result).

## Tests
- Client build and the boot smoke through `task.py finish`.
