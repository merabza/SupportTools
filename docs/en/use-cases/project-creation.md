# Project Creation

Bootstrap new projects from templates, import existing project
configurations, and keep dependencies up to date.

## Quick Reference

|Command|Purpose|
|-|-|
|`Create New Project` (template)|Generate a new solution from a template|
|`Import Project`|Register a previously exported project into local state|
|`Update Outdated Packages`|Sync repos and update NuGet packages across projects|
|`Update Front Npm Packages`|Update the npm packages of a project's React front to the versions of a new Vite project|
|`Check Solutions` / `Check Solution`|Show which projects still build from the sources of other repositories|
|`Clear All Groups All Solutions All Projects`|Wipe local working directories for all projects|

\---

## Templates

The template factory (`AppCreatorFactory`) currently produces three kinds:

|Template|Output|
|-|-|
|`Console`|CLI application, optionally with database/repositories/migrations|
|`Api`|REST API, optionally with database, carcass framework, identity, SignalR|
|`Razor`|Server-rendered web app (minimal extra projects)|

A `TemplateModel` controls the features each generated solution gets:
database, menu support, HTTPS, React frontend, carcass, Identity,
ReCounter, SignalR, FluentValidation, and which test projects to add.

\---

## If you need a new solution from a template

Use when starting a new project from scratch.

**Steps**

1. `Main Menu` → `Project Creator` submenu → select the template
2. Fill in the required fields:
* Project name (will be normalized to a valid class-name)
* Solution folder name
* Work folder path (where the solution will live)
* Security folder path (where secrets and key material are kept)
* Project type (Console / Api / Razor)
* For API projects with a database: short name and db part folder name
* Indent size for generated code
3. Optionally fill database parameters (dev + prod copy)

**Expected output**

* A new solution at the work folder path
* Project registered in SupportTools state under the chosen group
* Database settings recorded if provided

**Common pitfalls**

* **Missing security folder.** The creator logs an error and stops, but
doesn't re-prompt. Make sure the security folder exists and is
writable before starting.
* **Name collision.** An existing project with the same name aborts
creation. Rename and retry.
* **API without short name.** API templates need a short name and db
part folder for the database-related projects to be generated. Skip
these and you get an API without the data layer scaffolded.

\---

## If you need to register a previously exported project

Use when bringing a project's configuration onto a new machine.

This is **not Git clone**. Import reads a JSON file produced by
`Export Project` (from another machine) and registers its contents in
local state.

**Steps**

1. `Main Menu` → `Import Project`
2. Point to the exported JSON file

**What it does**

* Deserializes the JSON
* Validates that no project with this name already exists
* Clears `ServerInfos` and `AllowToolsList` on the imported project
(server assignments and per-tool toggles do not survive export/import)
* Adds the project and its declared Git repos to local parameters
* Persists the change

**Common pitfalls**

* **Server assignments lost.** Importing strips the project's server
list. You must redo `Create New Server Info` after import.
* **Allow-tools list lost.** The list of enabled per-project tools is
cleared. Reconfigure via `Select Project Allow Tools`.
* **Silent property drop.** Unknown fields in the JSON (e.g. from a
newer export format) are ignored without warning. Verify imported
settings look right before relying on them.
* **Git entry collisions.** If a Git entry from the import shares its
key with an existing one, the existing entry is overwritten — useful
for refreshes, dangerous for accidental overwrites.

\---

## If you need to update NuGet packages across projects

Use during routine maintenance to bump dependencies.

**Steps**

1. `Main Menu` → `Update Outdated Packages`

**What it does**

* Syncs all Git repositories first with the V3 sync (`Check`), so updates
land on current code. If a folder fails, it asks
`Continue updating packages?` (default `n`)
* Updates the C# repositories level by level, each in the folder of a
project that uses it and after the repositories it depends on: a
repository's turn comes when it is the only one left in the list of some
project (repositories of other types, e.g. React fronts, are not waited
for). When no project has a single one left, the repository used by the
most remaining projects goes first (e.g. `SupportToolsServerShared`)
* The repositories that get their turn together form a level and do not
depend on each other. Each project of the level is synced first
(`Prepare`), then up to 8 of its repositories are updated at the same
time, and then each project is synced again (`Update`). While they run,
the bottom of the console shows one line per repository with its current
step (`restore`, `dotnet outdated`, `check restore`), updated in place.
The results stay above it: how many package versions were updated, and
the errors in red with the tool's output. Repositories of projects that
share a folder are updated one after the other
* For each repository: syncs that project (V3, `Prepare`), runs
`dotnet restore` on its solution (only when the folder holds exactly one
`.sln`/`.slnx`) and then `dotnet outdated -r -u -n`, up to 3 attempts
without pausing, and syncs the project again (V3, `Update`) to commit and
push the update. V3 leaves unchanged folders alone, so these syncs reach
the Git server only for the folders that an earlier push made old or that
the update changed
* With `-n` the tool writes the new versions into `Directory.Packages.props`
itself. Without it, it ran `dotnet add package`, each with a restore, for
every project and package, which took minutes in the large repositories.
The tool drops the file's BOM; the command puts it back. When the versions
changed, one plain `dotnet restore` of the solution checks them in place of
the restores that `-n` skips
* If the sync before an update fails, that repository is skipped; if the
restore after the update fails, the update is still synced; if the sync
after it fails, the update stays local. The others go on
* At the end prints how long each phase took (the sync of all
repositories, the syncs before and after the updates, the package
updates) and the repositories whose sync, `dotnet outdated` or restore
after the update failed

The pre-restore uses the same MSBuild properties as `dotnet outdated`, so
the tool's parallel per-project restores become no-ops and stop colliding
on shared `obj` files ("Cannot create a file when that file already
exists"). The output of `dotnet restore` and `dotnet outdated` (stdout
and stderr) is not printed while they run; when one fails, it is shown
with the error.

**Common pitfalls**

* **No pre-check that `.csproj` files exist.** A misconfigured project
can cause errors mid-run; the run continues for other projects but
that one is incomplete.
* **No rollback on failure.** Partial updates persist if a project
fails. Use Git to revert if needed.
* **Re-sync between projects.** If you have local uncommitted changes
in a repo, the post-update sync will try to commit them with the same
batch message — verify the working tree is clean before starting.

\---

## If you need to update the npm packages of a React front

Use for a project with `SpaProjectName` (a React front) when its npm
packages are old. Bringing every package to its latest version breaks the
front, because some packages need others in an older version. The command
takes the versions that a new Vite project chooses instead.

**Steps**

1. (group) → `Projects List` → (project) → `Update Front Npm Packages`
(shown only for a local project with `SpaProjectName`)
2. Read the report and answer `Apply the new package versions to <front>?`

**What it does**

* Finds the front through `GitProjects`
(`ProjectFolderName\{SpaProjectFolderRelativePath}`) and stops when its
`package.json` or `package-lock.json` has uncommitted changes: the old
versions are restored from Git.
* Creates a new project with create-vite
(`npm create vite@latest <SpaProjectName> -- --template react-ts`, with
`--eslint` when the front uses ESLint) in
`TempFolder\FrontNpmPackagesUpdate\<project>\Template`.
* Copies the front to `...\Work\<front folder>` without `node_modules`,
`.git` (the code of the nested ReactAppCarcass clone is copied), the build
output and `package-lock.json`. In its `package.json` the packages of the
template get the template's version and the others are installed without a
version (`npm install <packages>`, `npm install --save-dev <packages>`), so
npm takes their latest version that fits the template's packages. The
template keeps the packages compatible: with `--eslint` it keeps
TypeScript 6, because typescript-eslint does not support TypeScript 7 yet.
A package whose version is not a registry version (`file:`, git, `npm:`)
stays as it is.
* Runs `npm run build` and `npm run test` (when the front has a `test`
script) in the copy. When one fails, nothing changes in the front and the
copy stays for inspection. `npm run lint` is only reported: new rules can
fail old code, so the question then defaults to `n`.
* Prints the report: the old and the new version of every package (major
changes marked), the template packages that the front does not have, the
template files (`eslint.config.js`, `tsconfig*.json`, `vite.config.ts`,
`index.html`) that differ in the front or are missing there, and the
JavaScript SDK of the `.esproj` with its latest version on NuGet. None of
these files is changed.
* On `y` copies `package.json` and `package-lock.json` into the front, runs
`npm ci` and `npm run build` there and deletes the work folder. Nothing is
committed: sync the front's Git afterwards.

**Common pitfalls**

* **Node.js outside the packages' engines.** npm prefers the versions whose
`engines` accept the running Node.js. With Node.js 23 (not an LTS) it
picks older vitest and jsdom versions and then fails on the peer dependency
of `@testing-library/jest-dom` 8. Use the Node.js LTS.
* **The configuration lags behind.** A major version of a tool may need a
new configuration: ESLint 10 with `eslint-plugin-react-hooks` 7 does not
load an `eslint.config.js` from 2025. Compare the files that the report
lists with the template in the work folder before you answer, or update
them by hand afterwards.
* **`npm ci` fails** when Visual Studio or a dev server holds
`node_modules`: stop them and run `npm ci` in the front. To go back:
`git checkout -- package.json package-lock.json`, then `npm ci`.

\---

## If you need to see which projects still build from other repositories' sources

Use after you switched a package to a project reference for a change, and
after `Distribute all packages`, to see what is left.

**Steps**

1. `Main Menu` → `Check Solutions` (every local project), or
`Main Menu` → `Project Groups List` → (group) → `Check Solutions`, or
(group) → `Projects List` → (project) → `Check Solution`

**What it does**

* Reads the solution file (`.slnx` or `.sln`) and the direct
`ProjectReference`s of the solution's own projects (the ones inside the
solution folder). The projects of other repositories in the solution list
do not count: they are kept there so that a switch from a package back to
a project reference lands on them.
* Judges each reference. Inside the solution folder it is fine. Inside the
parent folder of the solution folder it is `Needs Distribute Packages`
(blue) when `Distribute all packages` will switch it back to the package:
the project has `UseLocalPackages` on and the reference goes into the clone
of a package project of its gits list. It is fine when the project has
`UseLocalPackages` off or the git is no package (a front, code that only
this project uses), and `Needs attention` (red) otherwise. A reference
outside the parent folder is `Needs attention` (a far reference).
* A solution with none of these is `OK` (green). A missing or unreadable
solution, or a missing or unreadable own project, is `Needs attention` too.
* Prints one line per project with the status and its reasons, e.g.
`App: Needs Distribute Packages (Pkg)`. The project item then shows the
status after its build result (`local, Success, OK`), and the group item
the counts (`Needs attention: 1, Needs Distribute Packages: 3, OK: 8`).
* The results stay in memory only, like the build check results, until
SupportTools restarts. The main menu command clears the old results first;
the group and project commands replace only their own. Remote projects are
skipped, and a project without a solution file gets no status.

**Common pitfalls**

* **A far reference survives the distribution.** `Distribute all packages`
switches back only the references into the clones in the project folder.
When you switch a package to a project reference, take the clone next to
the solution, not a clone in another workspace.

\---

## If you need to wipe local working directories

Use when reclaiming disk space, or before a clean re-clone of everything.

**This is destructive.** It runs without confirmation and removes all
project working directories.

**Steps**

1. `Main Menu` → `Clear All Groups All Solutions All Projects`

**What it does**

* Iterates all projects (or a filtered subset)
* Calls `Clear One Solution` for each project
* Deletes the project working folders
* Excludes the tool's own `bin/Debug` directory from deletion

**Expected output**

* All registered project folders on disk are gone
* SupportTools state (the JSON parameter file) is untouched — projects
remain registered, ready to be re-cloned by `Sync All Projects All Gits V2`

**Common pitfalls**

* **No prompt.** As soon as you select the command, deletion starts.
There's no "are you sure?" guard.
* **Folder configuration matters.** If a project's work-folder path
points to a parent directory by mistake, the clear can reach further
than intended. Double-check folder paths in project parameters before
running.
* **Bin/Debug exclusion is location-sensitive.** The exclusion only
works when the tool runs from its standard build output. Running from
an unusual path can confuse the exclusion logic.

\---

## Related

* [Git Operations](git-operations.md) — what `Sync` does inside `Update Outdated Packages` and after import
* [Configuration](../configuration.md) — where exported/imported state
lives
* [Architecture](../architecture.md) — `LibAppProjectCreator`

