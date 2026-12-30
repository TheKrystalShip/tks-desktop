# The desktop's design canvas

https://claude.ai/artifact/DfwrjsMNSAd93KZHtWGyrE ("TKS Desktop"). It has two kinds of pages:

- **What the app shows now,** a page for each place on the screen, with a sheet for each part of it. They are drawn from the app's own code by what is in this folder, and never by hand.
- **Proposals and history:** what is drawn to be decided on, and the sheets that were, with their numbers and the reasons in the notes beside them.

## Drawing what the app shows

```bash
npm run draw                                   # every sheet, into design/out/project, with a picture of each in design/out/preview
npm run draw -- --only CardWaits               # one of them
npm run draw -- --live <canvas.json>           # and the canvas's index with them in it
```

`stage.jsx` holds the app's own components and stores. A state in `states/` says what the app would be told until it stands there, `draw.mjs` takes what then stands on the page, and `sheet.mjs` puts it on a sheet. So a frame cannot look other than the app does.

- **A state plays the app and draws nothing.** What cannot be reached by what the app is told is no state of it.
- **What another program writes** (the reasons, the rows of what is waited for) is written into the state and named in `says` with its file. The words have to stand in that file, or nothing is drawn.
- **Measures are read from the code** (`facts`), with a pattern that has to be found.
- **What a frame cannot show** stands in `rules`: when a thing comes, what goes first.
- **The time is made up and the same for every frame,** so two drawings of one version are alike to the letter. A frame has a browser context of its own, as the clock belongs to that.
- Every name, message and address is invented.

## Getting it onto the canvas

1. Read `project/canvas.json` of the canvas, and give it to `--live`. Everything else on it stays, and a sheet that was moved by hand stays where it was put.
2. Look at the pictures in `out/preview`.
3. Send `canvas.json`, `app.css` and the sheets that changed.

## When a version changes what is seen

Its proposal is drawn and decided on first. Once it is built, the states it adds are written here, and the sheets are drawn and sent in the same piece of work.
