SOUND EFFECTS
=============
Drop audio files (wav, ogg, mp3) into the folder of their kind. A file is matched to a sound by its NAME, so the
folder is only for tidiness. Several files named name_1, name_2 ... are played at random.

Board/    block_pick  block_drop  block_blocked  block_exit
Ui/       button_click  pause  resume
Timer/    countdown_tick  countdown_go  timer_caution  timer_danger
Result/   star_lit  win  lose

A sound with no file is silent; the game runs fine with none at all.
After adding files, the index (Resources/SfxBank.asset) updates by itself. To redo it by hand, or to see which
sounds are still missing: Tools > Block Out > Rebuild Sound Index / Report Sounds.
The full list and each sound's volume are in Assets/Scripts/View/Managers/SfxId.cs.
Remember to note where each borrowed sound came from in the README.
