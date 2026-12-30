import { createStore } from "@thekrystalship/krystal";

// appSettings.js — what the app holds of its settings, and what the page may ask of it (`src/Desktop/App/SettingsMessages.cs` declares both on the app's
// side). The app answers each with the whole of what holds now, so the page shows what is and never what was asked for.
//
//   app → page   { kind: "settings", version, model, monitors, monitor, system, startsAtSignIn, terminals, programs, open, speech, restarting, models, files, notices, update }
//   page → app   { kind: "open" }                          the page is there
//                { kind: "dark", on }                      the palette is a dark one: the title bar's
//                { kind: "monitor", number }               the monitor the bubble stands on
//                { kind: "startAtSignIn" | "terminals", on }
//                { kind: "speechMemory", on } | { kind: "speechThreads" | "speechRate", number }   the speech daemon starts again with it
//                { kind: "addProgram", program? }          one that is open, by its file's name; without it the person picks a file
//                { kind: "removeProgram", program }
//                { kind: "model", id }                     another language model of this computer: got first where it is not there, and loaded once this computer answers
//                { kind: "hearing" | "turn", id }          another speech model, got first where it is not there; "none" of `turn` is the pause alone
//                { kind: "ownModel" | "ownHearing" | "ownTurn" }   the person picks a file of their own
//                { kind: "stopGetting" | "delete", id }    a model, or an agent
//                { kind: "local" }                         this computer answers
//                { kind: "address" | "key", value }        where the model of another computer is, tried at once; with `answers` and the id "remote" it answers
//                { kind: "remoteModel", id }               another of that computer's models
//                { kind: "answers", id }                   another company's agent: got first, then signed in to in the browser, then it answers
//                { kind: "install", id }                   the person's browser opens where its maker says how its program is installed
//                { kind: "signIn", id }                    the person's browser opens at its maker's page, again when it did before
//                { kind: "option", id, option, value }     something the agent `id` lets be set, by its own ids
//                { kind: "folder" }                        the first start: the person picks where the models stand
//                { kind: "download" }                      the first start: gets what is missing
//                { kind: "pause" | "resume" }              the downloads
//                { kind: "addFolder", id? }                  a folder the assistant is to search, by the name in `files.near`; without it the person picks one
//                { kind: "removeFolder", id }
//                { kind: "index" | "stopIndexing" }          has everything indexed that waits, with the model got first where it is not there
//                { kind: "finding", id } | { kind: "ownFinding" }   the model that finds files; what was indexed with another is indexed again
//                { kind: "filesMatch", number }            how near a file has to come to be used unasked, in percent
//                { kind: "showFile" | "playGame", value }  what came of something that was waited for: a file's path, or Steam's address of a game
//                { kind: "notices", id, on }               whether the notifications of a program may be seen
//                { kind: "forgetNotices" | "openNotices" }   erases all that are kept; opens the system's own settings for them
//                { kind: "openLogs" | "openMicrophone" | "restart" }
//                { kind: "checkUpdate" | "update" | "stopUpdate" | "restartUpdate" }   asks for a newer version of the app, gets it, stops getting it, and restarts into it
//                { kind: "whatsNew" }                      the person's browser opens at that version's page
//                { kind: "checksUpdates", on }             whether it is asked for by itself

/** @typedef {{ name: string, program: string }} Program */
/**
 * @typedef {object} Model a model as the person picks one
 * @property {string} id the app's name of it, or the path of a file of the person's own
 * @property {string} name
 * @property {number} bytes
 * @property {"used" | "here" | "absent" | "getting" | "loading"} state
 * @property {number} got the bytes there are of it while it is being got
 * @property {boolean} recommended
 * @property {boolean} own a file of the person's own, which is theirs to delete
 * @property {string | null} unfit why it cannot run on this computer
 * @property {string | null} failed why it did not start when it was tried last
 */
/**
 * @typedef {object} Standing how the agent that answers stands, as the harness says it
 * @property {"ready" | "signed-out" | "spent" | "unreachable" | "down" | "refused" | "busy" | "no-models"} state
 * @property {string | null} until when there is something to use again
 * @property {string | null} account
 * @property {string | null} email
 * @property {{ window: string, percent: number, until: string | null, what?: string | null, count?: number | null, most?: number | null }[] | null} used
 * @property {"free-requests" | "credits" | null} [lacks] what is used up, where it is not all of it
 * @property {number | null} [credits] what is left to spend, in dollars
 */
/**
 * @typedef {object} Option one thing an agent lets be set, in its own words
 * @property {string} id
 * @property {string} name
 * @property {string | null} category `model`, `thought_level` or another word
 * @property {string} value the id of the choice that holds, or "true" or "false" for a switch
 * @property {Choice[] | null} choices none for a switch
 */
/**
 * @typedef {object} Choice
 * @property {string} id
 * @property {string} name
 * @property {number | null} [priceIn] what a million tokens read cost, in dollars; 0 for nothing, null where it is not known
 * @property {number | null} [priceOut] the same for a million written
 * @property {string | null} [unfit] why it cannot be chosen
 */
/**
 * @typedef {object} OnlineAgent another company's agent, which may answer in place of the language model
 * @property {string} id
 * @property {string} name
 * @property {string} goes whom the person's words and pictures go to
 * @property {number} bytes
 * @property {"used" | "here" | "absent" | "getting" | "loading" | "signing" | "missing"} state `absent` is what joins it to the app, `missing` its maker's program
 * @property {number} got
 * @property {string | null} failed
 * @property {Standing | null} standing
 * @property {Option[]} options what it lets be set
 * @property {number} disk what the app got for it takes of the disk
 * @property {string | null} problem why its maker's program cannot be used: not installed, or too old
 * @property {boolean} installed whether that is installed at all
 * @property {boolean} [page] whether its maker has a page that says how
 * @property {{ colour: number[], ink?: number[] | null, rows?: string[] | null, width: number, height: number }} look the bubble while it answers, and who sits in it
 */
/**
 * @typedef {object} RemoteModel the model on another computer
 * @property {string} address as it was typed
 * @property {string} host
 * @property {boolean} keyed there is a key for it, which the page is not told
 * @property {"used" | "here" | "absent" | "loading"} state `absent` until one was found that can answer
 * @property {string | null} model
 * @property {{ id: string, loaded: boolean }[]} models all that computer has
 * @property {boolean} asking what was typed is being tried
 * @property {boolean} plain nothing encrypts what goes there
 * @property {string | null} addressProblem
 * @property {string | null} keyProblem
 * @property {string | null} modelProblem
 * @property {boolean} away it answered before and does not now
 * @property {string | null} failed why it did not start to answer when it was tried last
 * @property {boolean} chosen it answers, or on the first start is to
 */
/**
 * @typedef {object} Models
 * @property {boolean} first the app has not all it needs: this is the first start
 * @property {{ name: string, gigabytes: number, problem: string | null } | null} card
 * @property {string} folder
 * @property {number | null} free the bytes free on that disk
 * @property {number} needed the bytes still to be got for what is chosen
 * @property {string} model the language model of this computer that answers, or is to when it is gone back to
 * @property {Model[]} list
 * @property {Model[]} hearing
 * @property {Model[]} turn
 * @property {OnlineAgent[]} online
 * @property {RemoteModel} remote
 * @property {Model[]} finding what finds the person's files
 * @property {{ parts: { id: string, name: string, bytes: number, got: number, done: boolean }[], running: boolean, problem: string | null }} download
 */
/**
 * @typedef {object} Files the folders the assistant searches
 * @property {{ id: string, name: string, path: string, files: number, online: number, problem: string | null }[]} folders `online`: files that are only in a cloud
 * @property {string[]} near the names of the folders most people keep things in that are not among them
 * @property {Index | null} index null while there is no folder
 */
/**
 * @typedef {object} Index
 * @property {"reading" | "waiting" | "getting" | "running" | "few" | "done"} state
 * @property {number} files those the state is about
 * @property {number} done how many of them are done
 * @property {number} minutes how long it takes, or still does
 * @property {number} byName files that are found by their names alone
 * @property {{ name: string, why: string }[]} unread those of them whose text could not be read
 * @property {number} download the megabytes to be got first
 * @property {number} got
 * @property {boolean} stops the assistant answers nobody meanwhile
 * @property {string | null} problem why the last run ended before its end
 * @property {number} match how near a file has to come to be used unasked, in percent
 * @property {number} matchAtFirst what that is until the person sets it
 */
/**
 * @typedef {object} AppSettings
 * @property {string} version
 * @property {string} model
 * @property {{ number: number, width: number, height: number }[]} monitors
 * @property {number} monitor
 * @property {"Windows" | "Linux"} system
 * @property {boolean | null} startsAtSignIn null where the system starts nothing by itself
 * @property {boolean | null} terminals whether terminals are kept off limits; null where the person's own list has none
 * @property {Program[]} programs those the person keeps the assistant out of
 * @property {Program[]} open those that are open and not among them
 * @property {{ keepMemory: boolean, threads: number, rate: number }} speech what the speech daemon runs with
 * @property {boolean} restarting
 * @property {Models} models
 * @property {Files} files
 * @property {Notices | null} notices null where the system has none to read
 * @property {Update | null} update null where the app does not update itself
 */
/**
 * @typedef {object} Update how the app stands to its newest version
 * @property {"current" | "checking" | "available" | "getting" | "ready"} state
 * @property {string | null} version the newer one
 * @property {number} bytes all that is to be got for it
 * @property {number} got
 * @property {string | null} checked when it was asked for last and there was an answer
 * @property {string | null} problem what went wrong with what the person asked for
 * @property {number} waits what is waited for, which ends with a restart
 * @property {boolean} alone it is asked for by itself
 */
/**
 * @typedef {object} Notices whose notifications the assistant may see
 * @property {boolean} shown whether the system shows notifications and lets the app read them
 * @property {string | null} goes whom what is looked up goes to; null while a model of this computer answers
 * @property {NoticeProgram[]} programs the installed programs, as the system lists them
 */
/**
 * @typedef {object} NoticeProgram
 * @property {string} id the system's of the program
 * @property {string} name
 * @property {boolean} on
 * @property {boolean} sends the system knows it to send some
 * @property {number} kept how many are kept
 * @property {string | null} last when the last of them came
 */

/** @param {ReturnType<typeof import("../appLink.js").appLink>} app */
export function createAppSettings(app) {
  const store = createStore({ told: /** @type {AppSettings | null} */ (null) });
  app.listen((message) => { if (message.kind === "settings") store.setState({ told: message }); });
  return Object.assign(store, { ask: (/** @type {string} */ kind, more = {}) => { app.tell({ kind, ...more }); } });
}
