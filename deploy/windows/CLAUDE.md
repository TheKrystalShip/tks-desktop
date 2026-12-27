# CLAUDE.md

- **`settings.env.example` does not reach an app that is installed.** `deploy.sh` copies the example beside the person's
  `settings.env` and leaves theirs as it is. A setting that is added or changed here has to be set there by hand. Say so in
  `CHANGELOG.md` and to the owner, or give it a default in the code.
- **Before you add a setting,** read `src/Desktop/App/CLAUDE.md`: a path has to be named in the code, and some values are not
  settings.
