# Signature and privacy

**Releases are not signed.** GitHub builds them from this repository, [tks-assistant](https://github.com/TheKrystalShip/tks-assistant) and [tks-voice](https://github.com/TheKrystalShip/tks-voice), at the commits that `deploy/windows/parts.env` names, and `SHA256SUMS.txt` beside each setup
program has its digest. The libraries of others are carried as their publishers made them.

**Privacy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. What is said, the pictures of the screen, what the assistant remembers and what it reads of the folders it was given stay on the computer, as long as a model of the computer answers. **When a person picks Claude Code, Codex or Antigravity in the settings,** their words as text, the pictures of the screen the assistant looks at, what it remembers of them and the pieces of their files that fit what they ask go to that company, under the account they sign in with and its terms: [Anthropic](https://www.anthropic.com/legal), [OpenAI](https://openai.com/policies/), [Google](https://antigravity.google/terms). The sound of their voice does not. The sign-in happens in their browser at that company's, and this program sees neither name nor password. The app
downloads the models a person picks from Hugging Face llama.cpp from GitHub, and what joins Claude Code and Codex to it from npm and Node.js, and their [privacy](https://huggingface.co/privacy) [policies](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) hold there. The setup program downloads
Microsoft's WebView2 on a computer that has none.

**Removing it:** Windows' *Settings*, *Apps*, *TKS Assistant*. It asks whether the models, the settings and the memory go too.
