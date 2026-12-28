# Signature and privacy

**Releases are not signed.** GitHub builds them from this repository, [tks-assistant](https://github.com/TheKrystalShip/tks-assistant) and [tks-voice](https://github.com/TheKrystalShip/tks-voice), at the commits that `deploy/windows/parts.env` names, and `SHA256SUMS.txt` beside each setup
program has its digest. The libraries of others are carried as their publishers made them.

**Privacy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. What is said, the pictures of the screen and what the assistant remembers stay on the computer. The app
downloads the models a person picks from Hugging Face and llama.cpp from GitHub, and their [privacy](https://huggingface.co/privacy) [policies](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) hold there. The setup program downloads
Microsoft's WebView2 on a computer that has none.

**Removing it:** Windows' *Settings*, *Apps*, *TKS Assistant*. It asks whether the models, the settings and the memory go too.
