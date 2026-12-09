# Discussion Board Starter Project

This repository provides the starter project for the **Discussion Board** ASP.NET Core assignment.

You will fork this repository into your own GitHub account and use your fork throughout the project. Your Git repository will serve as the working history of your project and will also be used to create the ZIP file you submit to Blackboard.

> **Important:** Do not download the repository as a ZIP file to begin the assignment. Fork the repository on GitHub and then clone your fork as described below.

## Current Project Status

| Lesson                               | Status                                                                                                                                 |
|--------------------------------------|----------------------------------------------------------------------------------------------------------------------------------------|
| Starter Project                      | ![Starter Project Tests](../../actions/workflows/starter-tests.yml/badge.svg)                                                          |
| Database Integration and Initial UI  | ![Database and UI Tests](../../actions/workflows/database-ui.yml/badge.svg)                                                            |
| Authentication                       | [![Authentication Tests](../../actions/workflows/authentication.yml/badge.svg)](../../actions/workflows/assignment-authentication.yml) |
| Authorization                        | ![Authorization Tests](../../actions/workflows/authorization.yml/badge.svg)                                                            |

Each badge shows the current status of the automated tests for that stage of the project. A new lesson's badge should initially be failing; it should become green as you complete that lesson's requirements.

## Project Environment

- .NET 10
- Rider-friendly repository
- Shared MSBuild settings in `Directory.Build.props`
- Local .NET tools in `.config/dotnet-tools.json`
- xUnit.net v3-generation tests using the 4.x package line and Microsoft Testing Platform v2
- SQLite development databases are generated state and are not committed

# Fork and Clone the Starter Repository

## Fork the Repository

Open the starter repository on GitHub and select **Fork** in the upper-right corner of the repository page.

This creates your own copy of the repository under your GitHub account.

You will make your changes in **your fork**, not in the original class repository.

## Clone Your Fork

On the GitHub page for **your fork**, select **Code → SSH** and copy the SSH repository address.

In a command-line terminal such as Git Bash, change to the directory where you keep your class projects with the cd command:

In Git Bash:
```bash
cd ~/RiderProjects/
```

In Windows Terminal:
```bash
cd $env:USERPROFILE\RiderProjects
```

In cmd.exe:
```bash
cd %USERPROFILE%\RiderProjects
```

Then run:

```bash
git clone <your-repository-address>
```

For example:

```bash
git clone git@github.com:yourusername/DiscussionBoard.git
```

Then enter the repository directory:

```bash
cd <repository directory>
```

## Verify Your Repository

Run:

```bash
git status
```

You should see a message similar to:

```text
On branch main
Your branch is up to date with 'origin/main'.

nothing to commit, working tree clean
```

Next, check which GitHub repository your local project is connected to:

```bash
git remote -v
```

The `origin` addresses should point to your GitHub fork. For example:

```text
origin  git@github.com:yourusername/DiscussionBoard.git (fetch)
origin  git@github.com:yourusername/DiscussionBoard.git (push)
```

## Add the Instructor Repository

Your fork is called `origin` locally and points to your repository on GitHub. You will also add the instructor's starter repository as a second remote called `upstream`.

You only need to do this once:

```bash
git remote add upstream git@github.com:WVUP/DiscussionBoard.git
```

Verify the configuration:

```bash
git remote -v
```

You should now see both `origin` and `upstream`.

---

# Open and Verify the Starter Project

Open `DiscussionBoard.slnx` in JetBrains Rider.

Allow Rider to restore the project's NuGet packages if necessary.

Before changing any code, verify that the starter project builds successfully.

From Rider, use **Build → Build Solution**.

You can also build from a terminal in the repository root:

```bash
dotnet build
```

Then run the automated tests:

```bash
dotnet test
```

Finally, run the ASP.NET Core application from Rider and verify that it opens successfully in your browser.

Do not begin the assignment until the starter project builds, the tests run, and the application starts successfully.

# Working with GitHub

Check your repository on GitHub and make sure your recent commits appear there in your main branch.

A good rule for this class is:

> **Pull when you begin. Commit while you work. Push before you leave.**

---

# Receiving Lesson Updates

New lesson requirements, automated tests, GitHub Actions workflows, and README updates are released through the course updater.

The updater receives instructor materials from `upstream` while leaving your normal `origin` workflow unchanged.

## Install the Next Lesson

Before installing a lesson update, make sure your current work is committed in git:

```bash
git status
```

Your working tree should be clean.

Then run:

```bash
dotnet run --project tools/CourseUpdater
```

The updater will:

1. Verify that your working tree is clean.
2. Fetch the available instructor lesson releases.
3. Determine the next lesson you need.
4. Install that lesson's tests, GitHub Actions workflow, README changes, and other instructor-provided files.

After the update is installed, run:

```bash
dotnet clean
dotnet restore
dotnet build
dotnet test
```

A newly released lesson may contain tests that fail at first. **This is expected.** Those tests describe behavior you will implement during the lesson.

Push the installed lesson update to your GitHub fork:

```bash
git push
```

## Check Lesson Status

To see which lesson updates have already been installed:

```bash
dotnet run --project tools/CourseUpdater -- --list
```

If the updater cannot install a lesson automatically, it will return the repository to its previous state. Run:

```bash
git status
```

and ask for assistance before trying to force the update.

# Before Submitting

Before creating your submission, make sure the project is in a working state.

Run:

```bash
dotnet build
```

Then:

```bash
dotnet test
```

Make sure all tests are passing.

Run the application and verify its behavior in your browser.

Next, check Git:

```bash
git status
```

You should see:

```text
nothing to commit, working tree clean
```

If you have changes that should be part of your assignment, commit them before continuing.

Finally:

```bash
git push
```

Verify on GitHub that your most recent commit appears in your repository and that all badges in your README are green.

---

# Submitting the Project to Blackboard

Your Blackboard submission should contain the **committed version** of your Git project.

From the root directory of the repository, run:

```bash
git archive HEAD -o <yourname>-DiscussionBoard.zip
```

For example:

```bash
git archive HEAD -o JaneSmith-DiscussionBoard.zip
```

This creates a ZIP archive from the most recent Git commit.

Because the archive is created by Git, files that are not tracked by the repository—such as build output and IDE-specific files—will not be included.

> **Important:** `git archive` includes only committed files. If you forgot to commit a change, that change will **not** be included in your submission.

After creating the archive, open the ZIP file and verify that it contains:

```text
src/
tests/
tools/
.course/
DiscussionBoard.slnx
global.json
README.md
```

Submit the resulting ZIP file to Blackboard along with the URL of your project's GitHub repository.

---

# Git Command Quick Reference

| Command | Purpose |
| --- | --- |
| `git status` | See the current state of your repository |
| `git diff` | See your uncommitted changes |
| `git pull` | Get changes from your GitHub fork |
| `git add .` | Stage your changes for a commit |
| `git commit -m "message"` | Create a checkpoint |
| `git push` | Send your commits to GitHub |
| `git log --oneline` | View your commit history |
| `dotnet run --project tools/CourseUpdater` | Install the next lesson update |
| `dotnet run --project tools/CourseUpdater -- --list` | Show installed lesson updates |
| `git restore <file>` | Discard uncommitted changes to a file |

## The Workflow to Remember

```text
START WORK
    ↓
git status
    ↓
git pull
    ↓
Make a small set of changes
    ↓
Build and test
    ↓
git add .
    ↓
git commit
    ↓
Continue working
    ↓
git push
    ↓
CHECK GITHUB
```

**Pull when you begin. Commit while you work. Push before you leave.**


---------------------------------------

# Final Project by Whittany Godfrey

## Project Overview

DiscussionGame is an ASP.NET Core Razor Pages application that allows registered users to participate in forums,
create discussions, publish replies, manage their profiles, and vote on discussions and posts.

The application uses ASP.NET Core Identity, Entity Framework Core, SQLite, Serilog, Docker, and Nginx.

## Completed Final Project Features

| Feature | Difficulty | Status |
| --- | --- | --- |
| Discussion and Post Voting | Medium | Completed |
| Application Statistics | Low | Completed |
| Customized Application Theme | Low | Completed |

### Discussion and Post Voting

- Authenticated users can upvote and downvote discussions and posts.
- Users can change or remove their existing votes.
- Vote totals and current selections are displayed.
- Bootstrap Icons provide thumbs-up and thumbs-down controls.
- Database constraints prevent duplicate votes for the same user and target.
- Server-side validation rejects invalid vote values and unavailable targets.
- Voting operations use POST requests with antiforgery protection.
- Votes persist in the SQLite database.
- Successful voting operations and validation failures use structured logging.

### Application Statistics

The homepage includes an arcade-themed scoreboard displaying:

- Total registered users.
- Total active forums.
- Total active discussions.
- Total active posts.

Statistics are calculated from the database using asynchronous aggregation queries through a dedicated application statistics service.

Soft-deleted forums, discussions, posts, and their applicable child content are excluded from the public statistics.

### Customized Application Theme

The application uses a Retro 80s Gaming Forum theme featuring:

- Dark backgrounds with neon purple, pink, and cyan accents.
- Retro typography and customized navigation.
- A homepage-exclusive Player One banner.
- Arcade-inspired decorative characters.
- Customized buttons, forms, discussion cards, and voting controls.
- Responsive layouts for desktop and mobile devices.
- Visible keyboard focus indicators.
- Accessible voting controls and application statistics.
- Consistent styling across application and Identity pages.

## Application Security

The application includes the following security protections:

- ASP.NET Core Identity authentication.
- Role-based administrator authorization.
- Owner-or-administrator authorization for editing content.
- Authentication requirements for forum participation.
- Antiforgery protection for state-changing requests.
- Server-side input validation.
- Content Security Policy (CSP).
- X-Content-Type-Options security header.
- Permissions-Policy security header.
- Restricted Nginx server version disclosure.
- Environment-based administrator credentials.
- Non-root Docker application execution.
- Trusted reverse proxy configuration.
- Structured security and application logging.

### Security Assessment

Betterleaks and OWASP ZAP were used to assess repository secrets and web application security.

The final OWASP ZAP Desktop automated scan reported:

| Risk Level | Findings |
| --- | ---: |
| High | 0 |
| Medium | 0 |
| Low | 0 |
| Informational | 3 |


## Automated Testing

All existing automated tests continue to pass.

| Testing Category                        | Number of Tests |
|-----------------------------------------| ---: |
| Before Final Features application tests | 153 |
| New voting service tests                | 12 |
| New voting HTTP security tests          | 19 |
| New application statistics tests        | 6 |
| Total automated tests                   | 190 |

Final verification results:

- Build: Successful.
- Automated tests: 190 passed.
- Failed tests: 0.

## Accessibility

Accessibility testing included:

- Desktop and mobile layout verification.
- Keyboard navigation.
- Visible keyboard focus indicators.
- Accessible voting control names.
- Responsive application statistics.
- Lighthouse accessibility testing.

The final homepage Lighthouse accessibility score was 100%.

# References and Tools

- Course final project assignment and DiscussionBoard starter repository
- Project repository: https://github.com/WhittCode/DiscussionBoard
- Microsoft ASP.NET Core documentation: https://learn.microsoft.com/aspnet/core/
- OWASP ZAP: https://www.zaproxy.org/
- Betterleaks: https://github.com/betterleaks/betterleaks
- Bootstrap Icons: https://icons.getbootstrap.com/
- Docker documentation: https://docs.docker.com/
- Lighthouse: https://developer.chrome.com/docs/lighthouse/

