## v1.5.3 (patch)

Changes since v1.5.2:

- [patch] Keep the redo history when a handler navigates a sibling stack during undo (Claude)
- Cover the netstandard link loop and long-link paths, and drop the empty namespace (Claude)
- Keep a state file's mode and symlink on the netstandard assets [patch] (Claude)
- Raise the undo provider's StateChanged without the stack's lock held [patch] (Claude)
- Suppress the CP0015 that fails pack since the ClearSavedStateAsync race fix [patch] (Claude)
- Join the temporary file name with Path.Join (Claude)
- Save a long-named state file, and one in a read-only directory [patch] (Claude)
- Read the racing state file raw only off Windows, where a reader blocks the swap (Claude)
- Let a save racing ClearSavedStateAsync finish instead of throwing [patch] (Claude)

