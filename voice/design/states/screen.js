// screen.js — what stands on the screen besides the bubble.

const AREA = "190,96,380,214", ROOM = "760x427";
const moment = (/** @type {number} */ opened, more = {}) => ({ area: AREA, room: ROOM, opened, ...more });

/** @type {import("./index.js").Sheet[]} */
export const SCREEN = [
  {
    id: "ScreenOutline", page: "screen", title: "On the screen · What is recorded is outlined", lead: "A dashed line opens round what is captured, from the upper left to the lower right corner, and the rest of the monitor stays darker for as long as it takes.",
    code: ["src/Desktop/Captures/Outline.cs", "src/Desktop/Windows/OutlineWindows.cs", "src/Desktop/Linux/X11/XOutline.cs", "src/Desktop/Tools/Operator.Capture.cs"],
    facts: [
      { what: "It opens in", from: "src/Desktop/Captures/Outline.cs", find: "Opens = TimeSpan.FromMilliseconds\\((\\d+)\\), Rests = TimeSpan.FromMilliseconds\\((\\d+)\\), Fades = TimeSpan.FromMilliseconds\\((\\d+)\\)", is: "$1 ms, rests $2 ms before anything is recorded, and fades in $3 ms" },
      { what: "The line", from: "src/Desktop/Captures/Outline.cs", find: "Line = (\\d+), Elbow = (\\d+), Dash = (\\d+), Gap = (\\d+)", is: "$1 px, an elbow of $2 px in each corner, dashes of $3 px with $4 px between them" },
      { what: "The rest of the monitor", from: "src/Desktop/Captures/Outline.cs", find: "Darkest = ([\\d.]+)", is: "darker by $1" },
    ],
    rules: ["It is in no capture, takes no click and no focus.", "It follows a window that is moved.", "Where the system moves nothing, it is there at once and gone at once.", "A picture of a part of the screen has the same outline. The red dot is on the bubble while a film is made."],
    columns: 2,
    states: [
      { name: "It opens", when: "Quick at first and slower at the end, in the palette's accent.", shows: "outline", outline: moment(0.3) },
      { name: "It rests", when: "A moment to see that it is the right thing.", shows: "outline", outline: moment(1) },
      { name: "It records", when: "Red.", shows: "outline", outline: moment(1, { red: true }) },
      { name: "It is over", when: "One fade. What was saved then stands in the card.", shows: "outline", outline: moment(1, { red: true, opacity: 0.4 }) },
    ],
  },
  {
    id: "ScreenMenu", page: "screen", title: "On the screen · The menu", lead: "A right click on the bubble, on the icon beside the clock, or on the button of the taskbar.",
    code: ["src/Desktop/App/DesktopApp.cs", "src/Desktop/App/DesktopApp.Updates.cs"],
    rules: ["The system draws it, so it is drawn here by hand. Its words are the app's.", "Settings cannot be picked while the models are loading."],
    says: { "src/Desktop/App/DesktopApp.cs": ["Mute microphone", "Unmute microphone", "Settings", "Close ", "Waiting for ", " (ends "], "src/Desktop/App/DesktopApp.Updates.cs": ["Update to ", "Restart to update"] },
    states: [
      { name: "As it is", shows: "menuOf", items: ["Mute microphone", "Settings", "", "Close TKS Desktop"] },
      { name: "Muted, and it waits for things", when: "The first line opens the page Waiting.", shows: "menuOf", items: ["Waiting for 3", "", "Unmute microphone", "Settings", "", "Close TKS Desktop (ends 3 waits)"] },
      { name: "A newer version is there", when: "The first line opens About.", shows: "menuOf", items: ["Update to 0.49.0", "", "Mute microphone", "Settings", "", "Close TKS Desktop"] },
      { name: "It is ready", when: "The first line restarts.", shows: "menuOf", items: ["Restart to update", "", "Mute microphone", "Settings", "", "Close TKS Desktop"] },
    ],
  },
];
