## v1.6.0 (minor)

Changes since v1.5.0:

- [patch] Keep the redo history when a handler navigates a sibling stack during undo (Claude)
- Lock SimpleUndoRedoProvider so stacks sharing it keep every action [patch] (Claude)
- Let factory-made stacks save and load without a cast [minor] (Claude)
- Cover the netstandard link loop and long-link paths, and drop the empty namespace (Claude)
- Keep a state file's mode and symlink on the netstandard assets [patch] (Claude)
- Raise the undo provider's StateChanged without the stack's lock held [patch] (Claude)
- Suppress the CP0015 that fails pack since the ClearSavedStateAsync race fix [patch] (Claude)
- Join the temporary file name with Path.Join (Claude)
- Save a long-named state file, and one in a read-only directory [patch] (Claude)
- Read the racing state file raw only off Windows, where a reader blocks the swap (Claude)
- Let a save racing ClearSavedStateAsync finish instead of throwing [patch] (Claude)
- Regenerate package validation suppressions after Polyfill 12 [patch] (matt-edmondson)
- Clear, check and load a symlinked state file through its target [patch] (#122) (matt-edmondson)
- Let a second concurrent first save replace the first one's state file [patch] (#108) (matt-edmondson)
- Tell handlers when a failed undo or redo is rolled back [patch] (#119) (matt-edmondson)
- Refuse to save a subclass item that JSON would save as its base type [patch] (#113) (matt-edmondson)
- Record nothing when LoadStateAsync loads the current stack [patch] (#110) (matt-edmondson)
- Roll back an undo or redo whose NavigationChanged handler throws [patch] (#112) (matt-edmondson)
- Keep a state file's permissions and symbolic link when saving over it [patch] (#114) (matt-edmondson)
- Add a SessionStart hook for Claude Code cloud sessions (#91) (matt-edmondson)
- Save navigation state through a temporary file [patch] (#105) (matt-edmondson)
- Report each navigation once when a provider executes actions as it registers them [patch] (#103) (matt-edmondson)
- Merge remote-tracking branch 'origin/main' into fix/95-redirect-during-undo (matt-edmondson)
- Track restoring threads on the stack instead of in a static field (matt-edmondson)
- Explain the empty redo loop in the redirect test (matt-edmondson)
- Use the library's real API names throughout docs/ [patch] (matt-edmondson)
- Don't record a redirect made by a NavigationChanged handler during undo or redo [patch] (matt-edmondson)
- Read the history and current index in one step in FromNavigationStack [patch] (matt-edmondson)
- Return null from LoadStateAsync for an item type JSON can't construct [patch] (Claude)
- Reject a loaded state with no current item but items, or any invalid state from a custom provider [patch] (Claude)
- Lock the navigation stack so concurrent navigation keeps its history [patch] (Claude)

## v1.5.3-pre.1 (prerelease)

Changes since v1.5.2:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.5.2 (patch)

Changes since v1.5.1:

- Regenerate package validation suppressions after Polyfill 12 [patch] (matt-edmondson)
- Clear, check and load a symlinked state file through its target [patch] (#122) (matt-edmondson)
- Let a second concurrent first save replace the first one's state file [patch] (#108) (matt-edmondson)
- Tell handlers when a failed undo or redo is rolled back [patch] (#119) (matt-edmondson)
- Refuse to save a subclass item that JSON would save as its base type [patch] (#113) (matt-edmondson)
- Record nothing when LoadStateAsync loads the current stack [patch] (#110) (matt-edmondson)
- Roll back an undo or redo whose NavigationChanged handler throws [patch] (#112) (matt-edmondson)
- Keep a state file's permissions and symbolic link when saving over it [patch] (#114) (matt-edmondson)
- Add a SessionStart hook for Claude Code cloud sessions (#91) (matt-edmondson)
- Save navigation state through a temporary file [patch] (#105) (matt-edmondson)
- Report each navigation once when a provider executes actions as it registers them [patch] (#103) (matt-edmondson)
- Merge remote-tracking branch 'origin/main' into fix/95-redirect-during-undo (matt-edmondson)
- Track restoring threads on the stack instead of in a static field (matt-edmondson)
- Explain the empty redo loop in the redirect test (matt-edmondson)
- Use the library's real API names throughout docs/ [patch] (matt-edmondson)
- Don't record a redirect made by a NavigationChanged handler during undo or redo [patch] (matt-edmondson)
- Read the history and current index in one step in FromNavigationStack [patch] (matt-edmondson)
- Return null from LoadStateAsync for an item type JSON can't construct [patch] (Claude)
- Reject a loaded state with no current item but items, or any invalid state from a custom provider [patch] (Claude)

## v1.5.2-pre.1 (prerelease)

Changes since v1.5.1:

- Bump MSTest.Sdk from 4.4.1 to 4.5.1 (dependabot[bot])

## v1.5.1 (patch)

Changes since v1.5.0:

- Lock the navigation stack so concurrent navigation keeps its history [patch] (Claude)

## v1.5.0 (minor)

Changes since v1.4.0:

- Record GoBack, GoForward, Clear and LoadStateAsync as undoable actions [minor] (matt-edmondson)
- Reject a null or whitespace DisplayName in the setter, as the constructor does [patch] (matt-edmondson)
- Return no state for an unreadable state file instead of throwing [patch] (matt-edmondson)
- Move CI onto the shared ci-shared.yml pipeline (Claude)

## v1.4.3 (patch)

Changes since v1.4.2:

- Reject a null or whitespace DisplayName in the setter, as the constructor does [patch] (matt-edmondson)

## v1.4.2 (patch)

Changes since v1.4.1:

- Return no state for an unreadable state file instead of throwing [patch] (matt-edmondson)

## v1.4.2-pre.1 (prerelease)

Changes since v1.4.1:

- Bump Polyfill from 11.4.1 to 11.4.3 (dependabot[bot])

## v1.4.1 (patch)

Changes since v1.4.0:

- Move CI onto the shared ci-shared.yml pipeline (Claude)

## v1.4.0 (minor)

Changes since v1.3.0:

- Keep a NavigationState's CreatedAt through a JSON round trip [minor] (Claude)

## v1.3.0 (minor)

Changes since v1.2.0:

- Back SimpleUndoRedoProvider with ktsu.UndoRedo [minor] (Claude)

## v1.2.1-pre.1 (prerelease)

Changes since v1.2.0:

- Bump Polyfill from 11.4.0 to 11.4.1 (dependabot[bot])

## v1.2.0 (minor)

Changes since v1.1.0:

- Merge remote-tracking branch 'origin/main' into fix/navigation-item-json-round-trip (Claude)
- Filter restored metadata with Where before copying it (Claude)
- Keep a NavigationItem's CreatedAt and Metadata through a JSON round trip [minor] (Claude)
- Raise one NavigateTo event from the previous page when loading state [patch] (Claude)
- Reject a saved state that contains null items [patch] (Claude)
- Merge remote-tracking branch 'origin/main' into fix/restore-position-repeated-page (Claude)
- Restore the saved position when the current page appears earlier in history (Claude)

## v1.1.2 (patch)

Changes since v1.1.1:

- Raise one NavigateTo event from the previous page when loading state [patch] (Claude)
- Reject a saved state that contains null items [patch] (Claude)

## v1.1.1 (patch)

Changes since v1.1.0:

- Merge remote-tracking branch 'origin/main' into fix/restore-position-repeated-page (Claude)
- Restore the saved position when the current page appears earlier in history (Claude)

## v1.1.0 (minor)

Changes since v1.0.0:

- Load navigation state saved by JsonFilePersistenceProvider (Claude)
- Add dotnet to TAGS.md (matt-edmondson)
- Gate Dependabot auto-merge on CI actually being green (Claude)
- ci: adopt the consolidated .NET workflow [patch] (Claude)
- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)
- chore: store icon.png in LFS as .gitattributes declares (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)
- Fix KTSU0001: add System.Memory and System.Threading.Tasks.Extensions references for netstandard targets [patch] (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- Sync .editorconfig (KtsuTools)
- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- chore: update ktsu.Sdk to 2.21.1 [patch] (matt-edmondson)
- chore: remove unused SourceLink package versions (matt-edmondson)
- chore: trim unused package version and source link refs (matt-edmondson)
- Remove stale files (matt-edmondson)
- Sync .github\workflows\dotnet.yml (KtsuTools)
- feat: Introduce NavigationStackFactory and SimpleUndoRedoProvider (matt-edmondson)
- Remove legacy build scripts (matt-edmondson)
- Refactor interfaces to enforce class constraints and update package references (matt-edmondson)
- Remove .github\workflows\project.yml (matt-edmondson)
- Update project configuration and dependencies (matt-edmondson)
- Fix using directive placement in NavigationStackTests.cs for consistency with coding standards (matt-edmondson)
- Enhance project documentation and metadata (matt-edmondson)
- Update project configuration and dependencies (matt-edmondson)
- Refactor navigation-related classes for clarity and performance (matt-edmondson)
- Refactor NavigationStackTests to use INavigation interface instead of INavigationStack. Updated test methods to reflect changes in navigation service implementation, ensuring consistency and improved readability. (matt-edmondson)
- Refactor navigation services and contracts to enhance code quality. Updated accessibility modifiers to public for several members, moved using directives inside namespace declarations, and renamed NavigationStack to Navigation for consistency. Improved structure in InMemoryPersistenceProvider, JsonFilePersistenceProvider, and other service files. (matt-edmondson)
- Refactor navigation interfaces and models to improve code quality and adhere to coding standards. Updated INavigationStack to INavigation, modified event handlers to use EventHandler\<T\> pattern, and ensured public accessibility modifiers are applied. Moved using directives inside namespace declarations to comply with IDE0065 rules across multiple files. (matt-edmondson)

## v1.0.35 (patch)

Changes since v1.0.34:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.34 (patch)

Changes since v1.0.33:

- Bump Polyfill from 11.3.0 to 11.4.0 (dependabot[bot])
- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.33 (patch)

Changes since v1.0.32:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.32 (patch)

Changes since v1.0.31:

- Bump MSTest.Sdk from 4.4.0 to 4.4.1 (dependabot[bot])

## v1.0.31 (patch)

Changes since v1.0.30:

- Add dotnet to TAGS.md (matt-edmondson)

## v1.0.30 (patch)

Changes since v1.0.29:

- Gate Dependabot auto-merge on CI actually being green (Claude)

## v1.0.29 (patch)

Changes since v1.0.28:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.28 (patch)

Changes since v1.0.27:

- ci: adopt the consolidated .NET workflow [patch] (Claude)

## v1.0.27 (patch)

Changes since v1.0.26:

- Bump Polyfill from 11.2.0 to 11.3.0 (dependabot[bot])

## v1.0.26 (patch)

Changes since v1.0.25:

- Bump the system group with 1 update (dependabot[bot])

## v1.0.25 (patch)

No significant changes detected since v1.0.24.

## v1.0.24 (patch)

Changes since v1.0.23:

- ci: make the SonarQube quality gate opt in [patch] (matt-edmondson)
- ci: adopt the unified dotnet workflow [patch] (matt-edmondson)

## v1.0.23 (patch)

Changes since v1.0.22:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.22 (patch)

Changes since v1.0.21:

- Bump the ktsu group with 9 updates (dependabot[bot])

## v1.0.21 (patch)

Changes since v1.0.20:

- chore: store icon.png in LFS as .gitattributes declares (matt-edmondson)
- docs: scope build badge to the default branch (matt-edmondson)
- docs: correct README, DESCRIPTION and TAGS metadata (matt-edmondson)

## v1.0.20 (patch)

Changes since v1.0.19:

- Fix KTSU0001: add System.Memory and System.Threading.Tasks.Extensions references for netstandard targets [patch] (matt-edmondson)

## v1.0.19 (patch)

Changes since v1.0.18:

- Bump Polyfill from 11.0.2 to 11.2.0 (dependabot[bot])

## v1.0.18 (patch)

Changes since v1.0.17:

- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.0.18-pre.1 (prerelease)

Changes since v1.0.17:

- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.0.17 (patch)

Changes since v1.0.16:

- Sync .editorconfig (KtsuTools)

## v1.0.16 (patch)

Changes since v1.0.15:

- Sync global.json (KtsuTools)
- Sync .github\workflows\dotnet.yml (KtsuTools)

## v1.0.15 (patch)

Changes since v1.0.14:

- chore: update ktsu.Sdk to 2.21.1 [patch] (matt-edmondson)

## v1.0.14 (patch)

Changes since v1.0.13:

- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.0.13 (patch)

Changes since v1.0.12:

- Bump Polyfill from 10.11.1 to 10.11.2 (dependabot[bot])
- Bump the ktsu group with 8 updates (dependabot[bot])

## v1.0.12 (patch)

Changes since v1.0.11:

- Bump Polyfill from 10.11.0 to 10.11.1 (dependabot[bot])

## v1.0.11 (patch)

Changes since v1.0.10:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.0.10 (patch)

Changes since v1.0.9:

- chore: remove unused SourceLink package versions (matt-edmondson)
- chore: trim unused package version and source link refs (matt-edmondson)
- Remove stale files (matt-edmondson)

## v1.0.9 (patch)

Changes since v1.0.8:

- Sync .github\workflows\dotnet.yml (KtsuTools)
- feat: Introduce NavigationStackFactory and SimpleUndoRedoProvider (matt-edmondson)

## v1.0.8 (patch)

Changes since v1.0.7:

- Remove legacy build scripts (matt-edmondson)

## v1.0.7 (patch)

Changes since v1.0.6:

- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync global.json (ktsu[bot])
- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])
- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync global.json (ktsu[bot])
- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.0.7-pre.3 (prerelease)

Changes since v1.0.7-pre.2:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])

## v1.0.7-pre.2 (prerelease)

Changes since v1.0.7-pre.1:

- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.0.7-pre.1 (prerelease)

Changes since v1.0.6:

- Merge remote-tracking branch 'refs/remotes/origin/main' (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync global.json (ktsu[bot])

## v1.0.6 (patch)

Changes since v1.0.5:

- Refactor interfaces to enforce class constraints and update package references (matt-edmondson)
- Remove .github\workflows\project.yml (matt-edmondson)

## v1.0.6-pre.4 (prerelease)

Changes since v1.0.6-pre.3:

- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])

## v1.0.6-pre.3 (prerelease)

Changes since v1.0.6-pre.2:

- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.0.6-pre.2 (prerelease)

Changes since v1.0.6-pre.1:

- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])

## v1.0.6-pre.1 (prerelease)

Changes since v1.0.5:

- Sync scripts\PSBuild.psm1 (ktsu[bot])
- Sync scripts\update-winget-manifests.ps1 (ktsu[bot])
- Sync .github\workflows\dotnet.yml (ktsu[bot])
- Sync .specstory\.gitignore (ktsu[bot])
- Sync .gitattributes (ktsu[bot])
- Sync .runsettings (ktsu[bot])

## v1.0.5 (patch)

Changes since v1.0.4:

- Update project configuration and dependencies (matt-edmondson)

## v1.0.4 (patch)

Changes since v1.0.3:

- Fix using directive placement in NavigationStackTests.cs for consistency with coding standards (matt-edmondson)
- Enhance project documentation and metadata (matt-edmondson)

## v1.0.3 (patch)

Changes since v1.0.2:

- Update project configuration and dependencies (matt-edmondson)

## v1.0.2 (patch)

Changes since v1.0.1:

- Refactor navigation-related classes for clarity and performance (matt-edmondson)

## v1.0.1 (patch)

Changes since v1.0.0:

- Refactor NavigationStackTests to use INavigation interface instead of INavigationStack. Updated test methods to reflect changes in navigation service implementation, ensuring consistency and improved readability. (matt-edmondson)
- Refactor navigation services and contracts to enhance code quality. Updated accessibility modifiers to public for several members, moved using directives inside namespace declarations, and renamed NavigationStack to Navigation for consistency. Improved structure in InMemoryPersistenceProvider, JsonFilePersistenceProvider, and other service files. (matt-edmondson)
- Refactor navigation interfaces and models to improve code quality and adhere to coding standards. Updated INavigationStack to INavigation, modified event handlers to use EventHandler\<T\> pattern, and ensured public accessibility modifiers are applied. Moved using directives inside namespace declarations to comply with IDE0065 rules across multiple files. (matt-edmondson)

## v1.0.0 (major)

- Enhance coding standards in derived cursor rules and add testing discussion documentation. Updated derived cursor rules to enforce namespace usage for using directives, require explicit accessibility modifiers, and adhere to .NET naming conventions. Included common build error guidelines to improve code quality and maintainability. (matt-edmondson)
- Add Directory.Packages.props and global.json for centralized package management and SDK configuration. Update Navigation.Core project to handle nullability with default(T?) in NavigationStack. Modify .specstory to include derived cursor rules backup and add testing procedures discussion documentation. (matt-edmondson)
- Add initial implementation of Navigation Stack Library with core features including navigation management, undo/redo support, and persistence. Introduced contracts, models, and services architecture, along with comprehensive documentation and examples. (matt-edmondson)
- Initial commit for Navigation (matt-edmondson)

