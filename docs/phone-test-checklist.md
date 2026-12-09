# Phone test checklist

One full run of the check on a real phone, in the order the app goes. Tick each line; note the phone model, OS version and anything odd next to it. Test with adults (see the plan's risks).

**Phone:** ______________________  **OS:** __________  **Build:** __________  **Date:** __________

## Before you start

- [ ] Volume up, silent switch off (iPhone), a well-lit room with 2–3 m of free floor
- [ ] A shelf or stack of books at about chest height to lean the phone on
- [ ] Install the APK (`Builds/Android/PostureCheck.apk`) or the Xcode build

## 1. Start screen

- [ ] App opens in portrait; app name and "Start check" button show
- [ ] The mascot plays its **waving animation** and **speaks** the greeting (text-to-speech voice, slightly slow and high)
- [ ] Tapping "Start check" stops the greeting

## 2. Floor scan (back camera)

- [ ] Camera permission prompt appears once; after allowing, the back camera image shows
- [ ] The hint is **spoken**; after ~2.5 s without floor it says to move the phone side to side
- [ ] When the floor is found, **teal squares pop in** from the middle of the floor area
- [ ] The squares **ripple out from the aiming dot** and twinkle; squares near the dot are brighter
- [ ] Squares fade out softly at the edges of the floor area (no hard edge)
- [ ] A table or sofa in view does **not** get squares
- [ ] A chime plays the first time a spot can be chosen; "Use this spot" becomes active
- [ ] "Use this spot": "Got it! That's the spot." is spoken, with a chime
- [ ] "Skip scan" also works and the check continues

## 3. Turn the phone

- [ ] The turn instruction is spoken, then the shelf hint
- [ ] The phone-flip animation plays
- [ ] Putting the phone down on the shelf moves on by itself (or "I'm ready" works)

## 4. Front scan

- [ ] Front camera image shows, mirrored like a selfie
- [ ] Setup hints ("Take one step back", "Move a little left") are spoken once and **not chattered** when you hover at an edge
- [ ] The circle shows on the floor where the spot was scanned
- [ ] "Jump onto the circle!" is only said when the circle is on screen; with the floor scan skipped it is never said
- [ ] "Freeze like a statue!" is spoken; about halfway through standing still, "Almost there, keep still!" is spoken
- [ ] Moving during the hold: "Oops, tiny wiggle!" is spoken and the hold restarts
- [ ] The mascot plays the step-in / step-back animations with those hints, and stands (animated) otherwise
- [ ] The mascot copies a lifted shoulder; its bubble edge turns orange past the threshold
- [ ] The bubble pulses gently while the mascot speaks
- [ ] "Awesome job!" with a chime when done

## 5. Side scan

- [ ] "Now turn sideways…" is spoken; turning sideways starts the hold
- [ ] Hold completes or gives up after the time limit (does not hang)

## 5b. Keep going?

- [ ] After the side scan the mascot asks; a card shows "Standing check done!" with **Keep going** (right) and **Finish** (left); "Skip step" is hidden
- [ ] A dot follows each hand; holding a hand on a button fills its ring in about 1.5 s and picks it
- [ ] Hanging arms and walking into view do not pick anything; a hand on each button picks nothing
- [ ] Tapping a button picks it straight away
- [ ] **Finish**: "All done! Great job!", then the badge; the result lists "Feet when walking" under "Not checked (finished early)" and is not "could not be measured"
- [ ] **Keep going**: the poses start

## 6. Guided poses

- [ ] Each pose is named out loud as it starts (airplane, reach up, star)
- [ ] Copying the outline turns each matching arm/leg line green, then the whole outline green and the ring fills, **standing far enough back to be fully in view** (hands may leave the picture)
- [ ] With hands outside the picture and the pose not matched for ~3 s: "Take a step back so I can see your hands!"
- [ ] An unmet pose name repeats after ~9 s of silence
- [ ] Airplane: the mascot does the airplane animation, and turns into a grey statue while you hold it
- [ ] "Almost! Keep holding!" halfway through a held pose; "Great pose!" with a chime when held
- [ ] A pose not done within its time limit is skipped with "Let's try the next one."

## 7. Walking check

- [ ] Stepping stones show from the circle towards the phone
- [ ] "Walk to me on the stones!" / "Now walk back to the circle!" are spoken at the right times
- [ ] With the floor scan skipped (or the circle off screen) it says "where you started" instead of "the circle"
- [ ] After each measured walk (except the last): "Nice walking! One more time." with a chime
- [ ] "You walked like a pro!" at the end
- [ ] At the start the mascot explains the walk, and a **How to walk** card shows under it for the whole walk: a looping walker on stones and four numbered steps
- [ ] The card's live line shows "Walk 1 of 3", steps counted going up while walking, and green/orange "Feet seen", "Facing the phone", "Heels and toes clear"
- [ ] Walking past the last stone (feet leave the bottom of the picture) or turning back early near the end still counts the walk
- [ ] A walk with no steps on a foot gives a reason, spoken and in orange on the card (try: feet out of the picture, walking sideways, sliding the feet)
- [ ] If the feet could not be measured, the parent result says why next to "Feet when walking"
- [ ] With normal slow walking in good light, at least 2 of 3 walks count steps on both feet

## 8. Badge (child screen)

- [ ] The medal pops in over turning rays; confetti falls; the mascot plays its happy (sparkle) animation and speaks the badge line with a chime
- [ ] **No result, value or sign is shown or spoken** on this screen
- [ ] A quick tap on "Grown-ups: press and hold" does nothing; holding about a second fills the bar and moves on

## 9. Parent result screen

- [ ] Nothing is spoken on this screen
- [ ] Headline matches the check: orange "We noticed a few signs. You may think of seeing a doctor." / teal "Looks good…" / grey "…some parts could not be measured…"
- [ ] Flagged signs are listed in plain words; missing parts are listed under "Could not measure"
- [ ] **Position pictures** show for front, side, each pose and walking, cropped around the body and mirrored like the live view
- [ ] Lines sit on the body (shoulders, hips, legs; ear–shoulder–hip on the side picture); flagged signs are **orange**
- [ ] A pose that was not held shows a grey outline and "(not held)"
- [ ] Tapping a picture opens it with **details below**: front = shoulders, hips, both knees; side = head; walking = both feet. Each shows the value, in/outside range, the expected range, what it means and where the limit comes from
- [ ] Tapping a pose picture shows held / not held, the time, and each arm/leg angle against its aim ("matches" / "off" / "not seen")
- [ ] The details scroll when they do not fit; "<" and ">" step through; "Close" closes
- [ ] The page scrolls smoothly; nothing is hidden under the bottom buttons
- [ ] "This is not a diagnosis." shows
- [ ] "Measured values" opens the numbers; flagged values are orange; "Close" works
- [ ] "Learn about each sign" lists all five; the noticed ones come first, orange, marked "noticed"
- [ ] Tapping one slides a sheet up over a dimmed screen; the animation loops (shoulder/hip line tilting and turning orange, knees in and out, head moving forward, feet turning in and out)
- [ ] The sheet scrolls; sources open in the browser; "×" or tapping the dimmed area slides it down
- [ ] "Learn more ›" under each value in a picture's details opens the same sheet on top

## 10. Reminder

- [ ] "Remind me to check again in 3 months": the notification permission prompt appears (Android 13+ / iPhone)
- [ ] After allowing, the button reads "Reminder set for <date 3 months ahead>"
- [ ] Denying: the button says notifications are off; tapping it opens the phone's notification settings
- [ ] Quick delivery test (optional): set `"months": 1` in config.json, or change the phone's date forward, and check the notification arrives with the generic text (no result in it)
- [ ] Android: the reminder survives a phone restart

## 11. Check again

- [ ] "Check again" returns to the start screen; the back camera floor scan starts again and works
- [ ] The second run's front camera, voice and result screen work like the first (no leftovers from the first run)

## Privacy

- [ ] No pictures or results remain after "Check again" or closing the app (no new files in the gallery or app storage)
- [ ] Airplane mode: the whole check still works (nothing needs the network)
