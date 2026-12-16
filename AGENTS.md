# Agent guidelines

## Code style

- XML doc comments are fine when they add information the name and signature don't (contract, units, exceptions, side effects).
- Do not write narrative comments that describe what the code does or how it got there.
- Leave existing comments as they are.

## API methods

- One method per request. Don't keep sync and async variants side by side; use the async one with the `Async` suffix.

## UI handlers

- Don't write `async void` event handlers. Run their async work through `this.RunSafelyAsync(...)`, so an unexpected exception shows an alert instead of crashing the app.

## Commits and pull requests

- Never run `git commit` or `git push`, or open a pull request, unless the user explicitly asks for it in that turn. Leave finished work uncommitted and say so.
- Do not add AI attribution anywhere: no `Co-Authored-By` trailers for AI assistants and no "Generated with ..." lines in commit messages or pull request descriptions.

## Secrets and credentials

- Never print, quote, log, save or otherwise output logins, passwords, session cookies, access/refresh tokens or other credentials, even when they are visible in tools such as browser dev tools or network logs. Save such request or response bodies to a temporary file outside the repository, inspect only their structure, and delete the file afterwards.
- Do not use a session or credentials that were not explicitly given for the task.
- Do not commit credentials, tokens or captured personal data.
