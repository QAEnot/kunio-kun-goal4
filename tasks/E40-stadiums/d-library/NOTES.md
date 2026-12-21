# E40.d — Shared local stadium pictures

## Changes
- Game.Content/Packs/StadiumPictureLibrary.cs stores independent gallery entries under
  mods/Stadiums/Pictures. The stable GUID is the only filename input. Names and pictures are
  editable independently of stadium files. StadiumFile.cs exposes the existing atomic JSON
  writer and size-limited reader internally. StadiumObject.cs fits a copy to the receiving map.
- TeamEditor/StadiumEditor.Gallery.cs adds thumbnails, name filtering, multi-file import,
  rename, removal confirmation, insert, replacement and the temporary-directory smoke.
  StadiumEditor.Objects.cs, StadiumEditor.Png.cs and StadiumEditor.cs connect the UI and import.
- Tests in StadiumPictureLibraryTests.cs. Usage and file format in docs/CONTENT_PACKS.md §3.8.1.

## Decisions and limits
- A direct PNG object import remembers its converted picture immediately. A gallery write
  failure leaves the object in the editor and reports the error. The full paint layer remains
  independent. Pictures embedded in old designs can be collected explicitly from a selection.
- Deduplication compares dimensions and palette pixels including transparency. Titles have up
  to 60 characters. Gallery operations are independent of stadium undo. No external path is
  needed to play, edit, share or recover a design after removing a library entry.
- One reusable source up to 1024 × 368 is fitted to the stands if necessary. These limits
  are the existing map extents. No changes to the protocol, simulation, packs or ROM.

## Verification
- Full Game.Content.Tests passed all 217. Coverage includes naming collisions, folder safety,
  malformed JSON isolation, saved design independence, resizing and reload.
- Headless Godot and Windows export smoke passed. Exercised thumbnail creation, selection,
  Cyrillic search, rename, reuse, replacement, independent deletion and a batch containing
  a bad PNG and two copies of a valid file. The 720 × 120 source returned a 512 × 85 copy.
  Native file selection and visual layout were not inspected manually.
- Local client and editor in artifacts/E40d-build/kunio-stadium. No generated pictures committed.

## Follow-up
For large collections consider optional tags and filtering by purpose.
