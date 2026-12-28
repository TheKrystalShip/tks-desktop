import "@thekrystalship/krystal/styles.css";
import "@thekrystalship/krystal-chat/styles.css";
import { createRoot } from "react-dom/client";
import { createAssistantClient } from "@thekrystalship/krystal-chat";
import { appLink } from "./appLink.js";
import { followChoices } from "./choices.js";
import { Voice } from "./Voice.jsx";

// The front that serves this page signs nobody in, so the bearer the client sends is never read.
const client = createAssistantClient({ baseUrl: window.location.origin, session: { fresh: async () => "local" } });

followChoices();
createRoot(document.getElementById("root")).render(<Voice client={client} app={appLink()} />);
