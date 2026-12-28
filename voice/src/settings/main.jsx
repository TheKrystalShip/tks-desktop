import "@thekrystalship/krystal/styles.css";
import "@thekrystalship/krystal-chat/styles.css";
import { createRoot } from "react-dom/client";
import { createAssistantClient } from "@thekrystalship/krystal-chat";
import { appLink } from "../appLink.js";
import { followChoices } from "../choices.js";
import { createAppSettings } from "./appSettings.js";
import { Settings } from "./Settings.jsx";

// The front that serves this page signs nobody in, so the bearer the client sends is never read.
const client = createAssistantClient({ baseUrl: window.location.origin, session: { fresh: async () => "local" } });

followChoices();
createRoot(document.getElementById("root")).render(<Settings app={createAppSettings(appLink())} client={client} />);
