# Publishing Foxtran to GitHub

This guide documents the current Foxtran release workflow for `adfoxtheme/foxtran`.

## Which folder to use

- Main project folder: `C:\Users\ihoan\Downloads\foxtran`
- Publishing clone used for Git operations: `C:\Users\ihoan\AppData\Local\Temp\foxtran-publish`
- GitHub repository: <https://github.com/adfoxtheme/foxtran>

The publishing clone is a separate Git checkout. Editing the main project folder does not automatically update it. Before publishing, copy the intended source changes from the main project into the publishing clone, then review the files there. Do not copy the publishing clone's `.git` folder.

If the publishing clone no longer exists, recreate it in PowerShell:

```powershell
cd "$env:TEMP"
git clone https://github.com/adfoxtheme/foxtran.git foxtran-publish
```

The folder may be owned by the Codex sandbox account. For that reason, use `git -c safe.directory=...` on Git commands in the publishing clone. This avoids changing the user's global Git safety settings.

## Publish a new version

Use the next version number consistently in the app, installer, and release tag. For example, the next version after `0.4.12` is `0.4.13`.

1. Update the version in the source files and installer configuration. Review the changes and make sure the installer still produces `dist\Foxtran-Setup.exe`.
2. Copy the updated files from the main project folder to the publishing clone, preserving the repository structure. Do not copy `.git`, `target`, or generated `dist` output.
3. In PowerShell, enter the publishing clone and check the remote and changes:

   ```powershell
   cd "$env:TEMP\foxtran-publish"
   git -c safe.directory="$env:TEMP/foxtran-publish" remote -v
   git -c safe.directory="$env:TEMP/foxtran-publish" status --short
   ```

   `origin` should point to `https://github.com/adfoxtheme/foxtran.git`.

4. Stage and commit the reviewed changes:

   ```powershell
   git -c safe.directory="$env:TEMP/foxtran-publish" add -A
   git -c safe.directory="$env:TEMP/foxtran-publish" commit -m "Prepare Foxtran 0.4.13 release"
   ```

   Adjust the commit message to the version being published. If Git says there is nothing to commit, inspect `git status` and confirm the intended files were copied.

5. Create an annotated tag and push the branch and tag:

   ```powershell
   git -c safe.directory="$env:TEMP/foxtran-publish" tag -a v0.4.13 -m "Foxtran 0.4.13"
   git -c safe.directory="$env:TEMP/foxtran-publish" push origin main refs/tags/v0.4.13
   ```

   Replace `0.4.13` with the version you prepared. Do not reuse an existing tag. If the tag was already pushed, check GitHub before attempting any force push.

## Where the installer appears

Pushing a tag that starts with `v` triggers the `Foxtran Windows` GitHub Actions workflow. It runs the project checks, builds the Windows app, creates the Inno Setup installer, and then publishes a GitHub Release with `Foxtran-Setup.exe` attached.

- Workflow status: <https://github.com/adfoxtheme/foxtran/actions>
- Published installers: <https://github.com/adfoxtheme/foxtran/releases>

The tag appearing in GitHub does not mean the installer is ready yet. Wait for the tag's workflow run to finish successfully, then open Releases and download `Foxtran-Setup.exe` from that version. If the workflow fails, open its run and inspect the failed `build` or `release` job before retrying.

## Verify the pushed version

After pushing, PowerShell should report that `main` and the new tag were pushed. Verify the tag and the workflow run in GitHub Actions. Confirm the corresponding Release contains `Foxtran-Setup.exe` before sharing the download link.
