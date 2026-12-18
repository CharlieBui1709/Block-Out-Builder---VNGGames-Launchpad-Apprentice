SOUND EFFECTS
=============
Put your audio files (wav, ogg, mp3) in the folder of their kind, just to keep them tidy:

  Board/    Ui/    Timer/    Result/

Then DRAG each file onto its slot:

  1. In the Hierarchy select  Managers > SfxManager.
  2. In the Inspector, the slots are grouped under Board / Ui / Timer / Result, one per sound.
     Hover a slot to see what it is for. Drag one or more files onto it
     (several files on one slot are played at random).

Slots to fill (14):
  Board    Block Pick, Block Drop, Block Blocked, Block Exit
  Ui       Button Click, Pause, Resume
  Timer    Countdown Tick, Countdown Go, Timer Caution, Timer Danger
  Result   Star Lit, Win, Lose

An empty slot is a silent sound. The game runs the same with none, some or all of them filled.
Tools > Block Out > Report Sounds lists the slots still empty.
Running Tools > Block Out > Build Game Scene again keeps what you dragged in.

Background music is separate: Managers > MusicManager, one slot for the track.

Loudness of each sound, and how often it may repeat, are in Assets/Scripts/View/Managers/SfxManager.cs
(class SfxInfo). Remember to note where each borrowed sound came from in the README.
