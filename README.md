# BRICKcity

Pictures for Brick's City menus made in MENUEshop.

`images/` holds what MENUEshop's **Make plugin** puts in `exports\images`. The exported plugin asks the
ImageLibrary plugin to download each picture from:

    https://raw.githubusercontent.com/Dekoderss/BRICKcity/main/images/

Put that address in MENUEshop's **Project settings > Pictures from**. The repository must be public,
or ImageLibrary can't download the pictures.

## Folders

- `images/` - menu pictures the plugins download through ImageLibrary.
- `plugins/` - ready plugins. `BrickCityPrisonMenus.cs` already points at `images/` above.
- `PROJECTSV2/` - copy of `M:\projectV3\PROJECTSV2` (editor, projects, timer). See `.gitignore` for what is left out.
