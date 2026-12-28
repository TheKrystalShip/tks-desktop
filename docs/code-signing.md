# Signature and privacy

**Releases are not signed.** GitHub builds them from this repository, [tks-assistant](https://github.com/TheKrystalShip/tks-assistant) and [tks-voice](https://github.com/TheKrystalShip/tks-voice), at the commits that `deploy/windows/parts.env` names, and `SHA256SUMS.txt` beside each setup
program has its digest. The libraries of others are carried as their publishers made them.

**Privacy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. What is said, the pictures of the screen and what the assistant remembers stay on the computer, as long as a model of the computer answers. **When a person picks Claude Code in the settings,** their words as text, the pictures of the screen the assistant looks at and what it remembers of them go to Anthropic, under the account they sign in with and its [terms and privacy policy](https://www.anthropic.com/legal). The sound of their voice does not. The sign-in happens in their browser at Anthropic's, and this program sees neither name nor password. The app
downloads the models a person picks from Hugging Face and llama.cpp and Claude Code's adapter from GitHub, and their [privacy](https://huggingface.co/privacy) [policies](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) hold there. The setup program downloads
Microsoft's WebView2 on a computer that has none.

**Removing it:** Windows' *Settings*, *Apps*, *TKS Assistant*. It asks whether the models, the settings and the memory go too.
