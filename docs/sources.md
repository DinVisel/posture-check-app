# Sources and credits

The papers, models and tools the app is built on. The same list (including the flag-limit studies) is shown in the app on the **Sources** screen (start screen and parent result screen); it lives in `StreamingAssets/config.json` under `"sources"`, so keep the two in step.

## Body tracking

1. Bazarevsky, V., Grishchenko, I., Raveendran, K., Zhu, T., Zhang, F., & Grundmann, M. (2020). *BlazePose: On-device Real-time Body Pose tracking.* CVPR Workshop on Computer Vision for Augmented and Virtual Reality, Seattle, WA. https://arxiv.org/abs/2006.10204
   Used for: the pose detector and landmark models that find the 33 body points (`PoseTracker.cs`).
2. Lugaresi, C., Tang, J., Nash, H., McClanahan, C., Uboweja, E., Hays, M., Zhang, F., Chang, C.-L., Yong, M. G., Lee, J., Chang, W.-T., Hua, W., Georg, M., & Grundmann, M. (2019). *MediaPipe: A Framework for Building Perception Pipelines.* arXiv:1906.08172. https://arxiv.org/abs/1906.08172
   Used for: the detector-then-tracker pipeline (the detector only runs when tracking starts or is lost; 1.25 crop scale).
3. Google AI Edge. *Pose landmark detection guide* (MediaPipe Pose Landmarker). https://developers.google.com/edge/mediapipe/solutions/vision/pose_landmarker
   Used for: the landmark numbering 0–32 (`BodyPoint.cs`) and the lite / full model variants.
4. Unity Technologies. *BlazePose for Unity Inference Engine* (Hugging Face). https://huggingface.co/unity/inference-engine-blaze-pose
   Used for: `Assets/Models/pose_detection.onnx`, `pose_landmarks_detector_full.onnx`, `pose_landmarks_detector_lite.onnx` and `anchors.csv`. *Link not checked: Hugging Face could not be reached when this list was made. Confirm this is where the models were downloaded from, and note their licence.*

## Signal smoothing

5. Casiez, G., Roussel, N., & Vogel, D. (2012). *1€ Filter: A Simple Speed-based Low-pass Filter for Noisy Input in Interactive Systems.* Proceedings of CHI '12, Austin, TX, pp. 2527–2530. https://doi.org/10.1145/2207676.2208639 (project page: https://gery.casiez.net/1euro/)
   Used for: smoothing each body point (`OneEuroFilter.cs`, `PoseSmoother.cs`).

## Platform and libraries

6. Unity Technologies. *Inference Engine / Sentis* (`com.unity.ai.inference` 2.6). https://docs.unity3d.com/Packages/com.unity.ai.inference@2.6/manual/index.html — runs the models on the phone.
7. Unity Technologies. *AR Foundation* (`com.unity.xr.arfoundation` 6.x). https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.3/manual/index.html — floor scan (plane detection, raycasts).
8. Apple. *ARKit.* https://developer.apple.com/documentation/arkit — floor detection on iPhone.
9. Google. *ARCore.* https://developers.google.com/ar — floor detection on Android.
10. Unity Technologies. *Mobile Notifications* (`com.unity.mobile.notifications`). https://docs.unity3d.com/Packages/com.unity.mobile.notifications@2.4/manual/index.html — next-check reminder (`Reminder.cs`).
11. Android Developers. *TextToSpeech.* https://developer.android.com/reference/android/speech/tts/TextToSpeech — spoken lines on Android (`TextToSpeech.cs`).
12. Apple. *AVSpeechSynthesizer.* https://developer.apple.com/documentation/avfaudio/avspeechsynthesizer — spoken lines on iPhone (`PostureTts.mm`).
13. Adams, V. and contributors. *Nunito* typeface, SIL Open Font License 1.1. https://github.com/googlefonts/nunito (licence copy: `Assets/Resources/Fonts/Nunito-OFL.txt`).

## Flag limits

How a limit was chosen: a value is flagged when it lies outside the normal range for healthy children in the study. Where a study gives mean and standard deviation, that range is mean ± 2 SD, the usual definition (Staheli et al. 1985 use it too). Values are in `config.json` → `thresholds`.

| Measure | Limit in the app | Study value | Source |
| --- | --- | --- | --- |
| Shoulder tilt | over 5° | Acromion horizontal alignment, children 6–10 (n = 130): boys −0.65° ± 2.32°, girls −0.34° ± 2.12° → mean ± 2 SD ≈ ±5° | 14 (supported by 15) |
| Hip tilt | over 5° | ASIS horizontal alignment, same children: boys −0.52° ± 2.13°, girls −0.65° ± 2.17° → ≈ ±5° | 14 (supported by 16) |
| Knee (front view) | outside 0° to 12° | "Normal children aged 2–11 years had knock knee up to 12 degrees"; bow-legs after age 2 are abnormal | 17 |
| Foot angle when walking | outside 0° to +20° | "The normal range for children and adults is from 0° to +20°"; mild in-toeing is about −5° | 18, 19 |
| Head forward | over 20° | **Still a placeholder**, see below | 20, 21, 22 |

14. Souza, T. G., Valle, I. M. R., Batista, I. T. S., Gomes, L. E., & Carvalho, R. G. S. (2022). Avaliação postural: avaliação quantitativa da postura estática de crianças de seis a dez anos de idade [Postural assessment: quantitative evaluation of static posture in children from six to ten years old]. *Acta Fisiátrica, 29*(1), 18–24. https://doi.org/10.11606/issn.2317-0190.v29i1a170112 (Table 2; SAPo photogrammetry, CC BY 4.0)
15. Akel, I., Pekmezci, M., Hayran, M., Genc, Y., Kocak, O., Derman, O., Erdoğan, I., & Yazici, M. (2008). Evaluation of shoulder balance in the normal adolescent population and its correlation with radiological parameters. *European Spine Journal, 17*(3), 348–354. https://doi.org/10.1007/s00586-007-0546-0 — healthy 10–18-year-olds: shoulder height difference 7.5 ± 5.8 mm, clavicle angle 2.2° ± 1.7° (mean + 2 SD ≈ 5.6°); only 18.7% had perfectly level shoulders.
16. Moharrami, A., Mirghaderi, P., Hoseini Zare, N., Moazen-Jamshidi, M. M., Ebrahimian, M., & Mortazavi, S. M. J. (2023). Slight pelvic obliquity is normal in a healthy population: a cross-sectional study. *Journal of Experimental Orthopaedics, 10*, 57. https://doi.org/10.1186/s40634-023-00613-z — radiographs of 134 healthy adults (mean age 39.7): median 2.0°, 95th percentile 5.6°, independent of age.
17. Heath, C. H., & Staheli, L. T. (1993). Normal limits of knee angle in white children—genu varum and genu valgum. *Journal of Pediatric Orthopaedics, 13*(2), 259–262. https://pubmed.ncbi.nlm.nih.gov/8459023/ — 196 children aged 6 months to 11 years; greatest mean knock-knee 8° at age 4, under 6° by 11.
18. Staheli, L. T. (1983). In-toeing and out-toeing in children. *The Journal of Family Practice, 16*(5), 1005–1011. https://cdn.mdedge.com/files/s3fs-public/jfp-archived-issues/1983-volume_16-17/JFP_1983-05_v16_i5_in-toeing-and-out-toeing-in-children.pdf
19. Staheli, L. T., Corbett, M., Wyss, C., & King, H. (1985). Lower-extremity rotational problems in children: normal values to guide management. *Journal of Bone and Joint Surgery (Am), 67*(1), 39–47. https://doi.org/10.2106/00004623-198567010-00006 — the 1,000-limb normal-values study behind 18.
20. Abd-Elshafy, A., El-Meniawy, G., Abu El Azm, W., & El Fakharany, M. (2022). The relation of forward head posture with back muscle endurance in primary school children: a cross-sectional study. *Bulletin of Faculty of Physical Therapy, 27*, 50. https://doi.org/10.1186/s43161-022-00105-8 — children 7–10: forward head posture when the craniovertebral angle (CVA) is under 49° (citing Gadotti & Magee 2008); their group's mean CVA 50.17° ± 3.97°.
21. Gadotti, I., & Magee, D. (2008). Validity of surface measurements to assess craniocervical posture in the sagittal plane: a critical review. *Physical Therapy Reviews, 13*(4), 258–268. https://doi.org/10.1179/174328808X309250

### Caveats

- **The phone measures differently from the studies.** The studies used markers on bony points (acromion, ASIS), goniometers or X-rays. The app uses BlazePose joint centres from one camera, which are less precise (published MediaPipe knee-angle errors are about 3–4°). Expect some values near a limit to be flagged wrongly. Check the limits on test children before the usability test.
- **Knee:** Heath & Staheli measured the clinical tibiofemoral angle along the thigh and shin. The app measures the angle at the knee between hip, knee and ankle joint centres. In healthy children the joint-centre angle can read a few degrees less knock-kneed, so the 0° lower limit may flag some normal children as bow-legged.
- **Hip:** the app's hip points are the hip joints, not the ASIS. Moharrami 2023 measured adults on X-ray. Both studies agree on about 5°.
- **Shoulder:** Akel 2008 is adolescents on X-ray; it agrees with the photo study of 6–10-year-olds.

## Learn more sheets

The parent result screen has a "Learn about each sign" list; each sign opens a sheet (`InfoSheet.cs`) with an animation and short sections on what it is, how common it is, what can cause it, what it can lead to and when to see a doctor. The text is in `config.json` → `info`, with the sources for each sheet. Every point is taken from these pages or the studies above (14–20); keep it that way when editing.

23. NHS. *Scoliosis* (reviewed April 2023). https://www.nhs.uk/conditions/scoliosis/ — uneven shoulders are a sign; cause unknown in about 8 in 10 cases; not linked to posture, exercise or diet; usually no significant pain, some have back pain; mild cases often need no treatment; see a GP if you suspect it.
24. American Academy of Orthopaedic Surgeons, OrthoInfo. *Lower limb length discrepancy.* https://www.orthoinfo.org/en/diseases--conditions/limb-length-discrepancy — over 50% of people have a subtle difference; causes; limp and compensation (one hip higher, knee bent, toe walking); mixed evidence on low back pain.
25. AAOS, OrthoInfo. *Bowed legs (genu varum, Blount's disease).* https://www.orthoinfo.org/en/diseases--conditions/bowed-legs-blounts-disease — normal in toddlers; Blount's disease and rickets; see a doctor if not gone by age 3.
26. American Academy of Pediatrics, HealthyChildren.org. *Bowlegs and knock-knees.* https://www.healthychildren.org/English/health-issues/conditions/orthopedic/Pages/Bowlegs-and-Knock-Knees.aspx — knock-kneed until about 6, straight by 9–10; usually normal; bracing and shoes rarely help; see a doctor if knock knees persist after 7.
27. AAOS, OrthoInfo. *Intoeing.* https://www.orthoinfo.org/en/diseases--conditions/intoeing — causes; corrects itself in most children under 8; no pain or arthritis from intoeing; shoes and braces do not help; see a doctor with pain, swelling or a limp.
28. UCSF Benioff Children's Hospitals. *In-toeing and out-toeing in children.* https://www.ucsfhealth.org/childrens/care/conditions/in-toeing-and-out-toeing — causes of out-toeing; may stay the same or increase with growth; braces and shoes not effective.
29. Abdel-Aziem, A. A., Abdel-Ghafar, M. A., Ali, O. I., & Abdelraouf, O. R. (2022). Effects of smartphone screen viewing duration and body position on head and neck posture in elementary school children. *Journal of Back and Musculoskeletal Rehabilitation, 35*(1), 185–193. https://doi.org/10.3233/BMR-200334 — 34 boys aged 5–12: more than 4 h/day of smartphone use went with more head and neck flexion, also 30 minutes after use.

### Head forward: still a placeholder

The app measures the angle of the line from the shoulder to the ear against vertical, in degrees (0° = ear straight above the shoulder, positive = ear in front). This follows the plumb-line ideal posture, where the ear lobe sits over the shoulder (22). It is the same kind of angle as the **craniovertebral angle** (CVA) the studies use: the line from C7 (base of the neck) to the ear against horizontal, so roughly app angle ≈ 90° − CVA. But BlazePose has no C7 point, and the shoulder point sits in front of C7, so CVA cut-offs do not carry over. The CVA cut-offs also disagree: 49–50° is used for children (20, 21), but the 6–10-year-olds in study 14 had a mean C7–tragus angle of 44–46° ± 6°, which would put most of them below 49°. No study found gives normal values for the shoulder-to-ear angle in children.

The limit of 20° is a placeholder, about what the earlier placeholder ratio (0.15 of torso length) meant. To replace it, measure healthy children with the app and use mean + 2 SD, the same rule as the other limits.

22. Kendall, F. P., McCreary, E. K., Provance, P. G., Rodgers, M. M., & Romani, W. A. (2005). *Muscles: Testing and Function, with Posture and Pain* (5th ed.). Lippincott Williams & Wilkins. — the plumb-line standard posture (ear lobe over the shoulder joint).
