# The desktop's design canvas

https://claude.ai/artifact/DfwrjsMNSAd93KZHtWGyrE ("TKS Desktop"). Its pages:

- **Start here:** where each part of the app is to be seen, by what it is for and by place.
- **Bubble, Words beside it, Card under it, Settings, Installing, On the screen:** what the app shows now, a page for each place on the screen with a sheet for each part of it. They are drawn from the app's own code by what is in this folder, and never by hand.
- **Proposals:** what is drawn to be decided on, or decided and not built.
- **History:** the sheets by which each part was decided on, with their numbers and the reasons beside them. They show what was.

## Drawing what the app shows

```bash
npm run draw                                   # every sheet, into design/out/project, with a picture of each in design/out/preview
npm run draw -- --only CardWaits,SetFiles      # some of them
npm run draw -- --live <canvas.json>           # and Start here, and the canvas's index with all of them in it
```

`stage.jsx` (at the bubble) and `settings.jsx` (the settings and the first start) hold the app's own components and stores. A state in `states/` says what the app would be told until it stands there, `draw.mjs` takes what then stands on the page, and `sheet.mjs` puts it on a sheet. What the app paints itself, the bubble and the outline of a recording, `paint/` has the app's own C# paint. So a frame cannot look other than the app does.

- **A state plays the app and draws nothing.** What cannot be reached by what the app is told is no state of it. The two things the system draws, the menu and the setup program, are drawn by hand in `sheet.mjs`, and their sheets say so.
- **What another program writes** (the reasons, the rows of what is waited for) is written into the state and named in `says` with its file. The words have to stand in that file, or nothing is drawn.
- **Measures are read from the code** (`facts`), with a pattern that has to be found.
- **What a frame cannot show** stands in `rules`: when a thing comes, what goes first.
- **A new part of the app is entered in `FEATURES`** (`states/index.js`), or Start here does not have it. What is decided and not built stands in `OPEN`.
- **The time is made up and the same for every frame,** so two drawings of one version are alike to the letter. A frame has a browser context of its own, as the clock belongs to that.
- Every name, message and address is invented.

## Getting it onto the canvas

1. Read `project/canvas.json` of the canvas, and give it to `--live`. Everything else on it stays, and a sheet that was moved by hand stays where it was put.
2. Look at the pictures in `out/preview`.
3. Send what differs from the canvas, by the digests its list of files gives: `canvas.json`, `app.css`, the sheets, and the pictures of the bubble.

## A new idea

1. It is drawn on the page Proposals, with the next number of the whole canvas in its title and what it is about in a note beside it. `out/project/app.css` and the frames of a sheet are what it is made of, so it cannot be told from what stands beside it.
2. The owner decides on it there, and it is built after that.
3. Once it is built, the states it adds are written here, the sheets are drawn and sent in the same piece of work, and the proposal moves to History.
