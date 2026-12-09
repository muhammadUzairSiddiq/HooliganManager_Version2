#if UNITY_EDITOR
using UnityEngine;
using static PoliceActionAuthoring;
using D = System.Collections.Generic.Dictionary<string, float>;

/// <summary>
/// Police Mode action clips, authored in Humanoid muscle space (see PoliceActionAuthoring).
/// IDs follow Docs/Recovery/Police_Mode_Animations.md.
/// Conventions measured on the Swat rig with one-muscle sweeps (Artifacts/Recovery/PoliceCh1/poses/Calib *.png):
///  Arm Down-Up: -1 tight at the side, 0 ≈ 35° out, .5 horizontal, 1 overhead.
///  Arm Front-Back: NEGATIVE = forward (-1 ≈ straight ahead), positive = behind.
///  Forearm Stretch / Lower Leg Stretch: 1 straight, 0 ≈ 90°, -1 fully bent.
///  Upper Leg Front-Back: .6 standing, NEGATIVE = thigh forward (-.9 ≈ 90°), 1 = behind.
///  Spine Front-Back: positive = bend forward. Head Nod: negative = look down.
///  RootT.y keys are offsets from standing height (metres-ish, human scale ≈ 1); RootQ pitch + = lean forward.
/// </summary>
public static class PoliceActionLibrary
{
    public const string StandBaseState = "Disappointed";
    public const float StandBaseTime = 0f;
    const float N = float.NaN;

    // ── reusable fragments ──────────────────────────────────────────────────
    static D Arm(string s, float downUp, float frontBack, float forearm, float twist = 0, float handDU = N, float handIO = N, float foreTwist = N)
    {
        var d = Pose($"{s} Arm Down-Up", downUp, $"{s} Arm Front-Back", frontBack, $"{s} Forearm Stretch", forearm, $"{s} Arm Twist In-Out", twist);
        if (!float.IsNaN(handDU)) d[$"{s} Hand Down-Up"] = handDU;
        if (!float.IsNaN(handIO)) d[$"{s} Hand In-Out"] = handIO;
        if (!float.IsNaN(foreTwist)) d[$"{s} Forearm Twist In-Out"] = foreTwist;
        return d;
    }
    static D Arms(float downUp, float frontBack, float forearm, float twist = 0) => Combine(Arm("Left", downUp, frontBack, forearm, twist), Arm("Right", downUp, frontBack, forearm, twist));
    static D Leg(string s, float hip, float knee, float foot = 0, float spread = 0) =>
        Pose($"{s} Upper Leg Front-Back", hip, $"{s} Lower Leg Stretch", knee, $"{s} Foot Up-Down", foot, $"{s} Upper Leg In-Out", spread);
    static D Spine(float bend, float side = 0, float twist = 0) =>
        Pose("Spine Front-Back", bend, "Chest Front-Back", bend * .5f, "UpperChest Front-Back", bend * .3f, "Spine Left-Right", side, "Spine Twist Left-Right", twist, "Chest Twist Left-Right", twist * .6f);
    static D Head(float nod, float turn = 0, float tilt = 0) => Pose("Neck Nod Down-Up", nod * .5f, "Head Nod Down-Up", nod, "Head Turn Left-Right", turn, "Neck Turn Left-Right", turn * .4f, "Head Tilt Left-Right", tilt);
    static D Fist(string s, float close) => Pose($"{s}Hand.Index.1 Stretched", -close, $"{s}Hand.Index.2 Stretched", -close, $"{s}Hand.Middle.1 Stretched", -close, $"{s}Hand.Middle.2 Stretched", -close,
        $"{s}Hand.Ring.1 Stretched", -close, $"{s}Hand.Ring.2 Stretched", -close, $"{s}Hand.Little.1 Stretched", -close, $"{s}Hand.Little.2 Stretched", -close);
    static D Fists(float close) => Combine(Fist("Left", close), Fist("Right", close));
    static D Root(float drop, float pitch = 0) => Pose("RootT.y", -drop, "RootQ.x", Mathf.Sin(pitch * Mathf.Deg2Rad * .5f), "RootQ.w", Mathf.Cos(pitch * Mathf.Deg2Rad * .5f));
    static D Body(params D[] parts) => Combine(parts);

    // Arms
    static D ArmsDown => Arms(-.6f, .1f, .85f);
    static D HoldLow(string s) => Arm(s, -.58f, -.3f, .45f);                 // hands at the waist in front, elbows bent (carry / grip)
    static D ReachForward(string s, float lift = 0) => Arm(s, -.3f + lift, -.95f, .9f);
    static D BehindBack(string s) => Arm(s, -.5f, .7f, .15f, .4f);         // hands crossed at the small of the back
    static D HandToShoulder(string s) => Arm(s, -.35f, -.55f, -.85f);
    static D HandToHead(string s) => Arm(s, .25f, -.55f, -.7f);
    // Legs
    static D LegsStand => Body(Leg("Left", .6f, 1f), Leg("Right", .6f, 1f));
    static D LegsWide => Body(Leg("Left", .55f, .92f, 0, .25f), Leg("Right", .55f, .92f, 0, .25f));
    static D Stand => Body(ArmsDown, LegsStand, Spine(0), Head(0), Root(0), Fists(0));
    /// <summary>Right knee on the ground, left foot planted in front.</summary>
    static D KneelRight => Body(Leg("Left", -.75f, -.05f, .1f), Leg("Right", .55f, -.55f, -.5f), Root(.42f));
    static D Crouch => Body(Leg("Left", -.45f, -.35f, .25f, .15f), Leg("Right", -.45f, -.35f, .25f, .15f), Root(.36f), Spine(.35f));
    static D Bend => Body(Leg("Left", .1f, .45f), Leg("Right", .1f, .45f), Root(.16f), Spine(.95f), Head(.1f));
    static D Sit => Body(Leg("Left", -.85f, 0f), Leg("Right", -.85f, 0f), Root(.46f));
    static D SitOnGround => Body(Leg("Left", -.85f, .8f, .2f), Leg("Right", -.8f, .6f, .2f), Root(.76f, -14));
    static D LungeLeft => Body(Leg("Left", -.25f, .45f), Leg("Right", .95f, .95f, .3f), Root(.08f));

    public static void Define()
    {
        // ── O2 calm duty stance (also replaces the boxing idle on "Police Watch") ──
        DefPosed("Police Stand", 4.8f, loop: true);
        Key_(0, Stand, LegsWide, Arms(-.66f, -.22f, .62f, .35f), Fists(.2f));                 // hands loosely clasped at the belt
        Key_(2.4f, Spine(.03f, .03f), Head(-.03f, .3f), "RootT.x", .015f);
        Key_(4.8f, Spine(0), Head(0, 0), "RootT.x", 0);
        PreviewAt(0, .5f);

        // O4 radio: left hand to the shoulder radio, head tilts to it
        DefPosed("Police Radio", 2.4f);
        Key_(0, Stand);
        Key_(.35f, HandToShoulder("Left"), Head(-.1f, .3f, .15f));
        Key_(1.9f, HandToShoulder("Left"), Head(-.12f, .3f, .2f));
        Key_(2.4f, Stand);
        PreviewAt(0, .3f, .6f, 1f);

        // O5 cap on: right hand to the head and back
        DefPosed("Police Cap", 1.6f);
        Key_(0, Stand);
        Key_(.5f, HandToHead("Right"), Head(-.08f));
        Key_(1.0f, Arm("Right", .3f, -.5f, -.75f), Head(.05f));
        Key_(1.6f, Stand);

        // O6 line stance: feet wide, arms forward ready, slight crouch (loop)
        DefPosed("Police Line Stance", 2.6f, loop: true);
        Key_(0, Stand, Leg("Left", .3f, .6f, 0, .3f), Leg("Right", .3f, .6f, 0, .3f), Root(.1f), Spine(.15f), Arms(-.55f, -.45f, .72f), Fists(.15f));
        Key_(1.3f, Spine(.2f), Root(.12f), Head(-.05f));
        Key_(2.6f, Spine(.15f), Root(.1f), Head(0));

        // O9 wipe brow: right forearm across the forehead, exhale
        DefPosed("Police Wipe Brow", 1.8f);
        Key_(0, Stand);
        Key_(.5f, Arm("Right", .3f, -.85f, -.6f, -.3f), Head(.1f, -.1f));
        Key_(.9f, Arm("Right", .35f, -.55f, -.6f, -.3f), Head(.12f, .1f));
        Key_(1.8f, Stand, Spine(-.05f));

        // O10 calm palms: both palms down in front, "easy, easy"
        DefPosed("Police Calm Palms", 2.0f);
        Key_(0, Stand);
        Key_(.4f, Arms(-.3f, -.75f, .45f, -.3f), Head(-.05f));
        Key_(.9f, Arms(-.42f, -.7f, .55f, -.3f));
        Key_(1.4f, Arms(-.28f, -.78f, .45f, -.3f));
        Key_(2.0f, Arms(-.4f, -.7f, .55f, -.3f));

        // O11 talk: hand gestures, loop
        DefPosed("Police Talk", 2.4f, loop: true);
        Key_(0, Stand, Arm("Right", -.4f, -.55f, .15f, -.2f), Arm("Left", -.55f, -.2f, .4f), Head(0, .05f));
        Key_(.6f, Arm("Right", -.25f, -.7f, .35f, -.4f), Head(-.05f, -.08f));
        Key_(1.2f, Arm("Left", -.3f, -.65f, .25f, -.3f), Head(.03f, .1f));
        Key_(1.8f, Arm("Right", -.35f, -.6f, .2f, -.25f), Arm("Left", -.5f, -.3f, .4f), Head(0, 0));

        // O12 point away
        DefPosed("Police Point Away", 1.6f);
        Key_(0, Stand);
        Key_(.4f, Arm("Right", -.15f, -.95f, 1f), Fist("Right", .2f), Spine(0, 0, -.15f), Head(0, -.35f));
        Key_(1.2f, Arm("Right", -.1f, -.9f, 1f), Head(0, -.35f));
        Key_(1.6f, Stand);

        // O15 grab arm (paired with S7 Suspect Seized)
        DefPosed("Police Grab Arm", .8f);
        Key_(0, Stand);
        Key_(.3f, ReachForward("Left", -.15f), ReachForward("Right", -.25f), Spine(.15f), LungeLeft);
        Key_(.8f, HoldLow("Left"), Arm("Right", -.45f, -.6f, .4f), Fists(.6f), Spine(.2f), Leg("Left", .2f, .7f), Leg("Right", .8f, .9f), Root(.08f));
        Partner("Suspect Seized", new Vector3(0, 0, .6f), 0);

        // O16 takedown: push the suspect down to one knee, officer bends over him
        DefPosed("Police Takedown", 1.0f);
        Key_(0, HoldLow("Left"), Arm("Right", -.45f, -.6f, .4f), Fists(.6f), Spine(.2f), Root(.08f));
        Key_(.6f, Arm("Left", -.55f, -.55f, .55f), Arm("Right", -.45f, -.75f, .65f), Spine(.5f), Leg("Left", -.1f, .45f), Leg("Right", .8f, .85f), Root(.2f), Head(-.2f));
        Key_(1.0f, Spine(.45f), Root(.22f));
        Partner("Suspect Kneel Cuffed", new Vector3(0, 0, .6f), 0);

        // O17 cuff: kneel behind the suspect, hands working at his wrists ("click" at .55)
        DefPosed("Police Cuff", 2.2f);
        Key_(0, Spine(.45f), Root(.22f), Arm("Left", -.55f, -.55f, .55f), Arm("Right", -.45f, -.75f, .65f), Leg("Left", -.1f, .45f), Leg("Right", .8f, .85f));
        Key_(.5f, KneelRight, Spine(.3f), Head(-.3f), Arms(-.5f, -.6f, .3f, -.2f), Fists(.4f));
        Key_(.9f, "Left Forearm Stretch", .15f, "Right Forearm Stretch", .45f, "Right Hand Down-Up", -.4f);
        Key_(1.3f, "Left Forearm Stretch", .4f, "Right Forearm Stretch", .15f, "Right Hand Down-Up", .2f, "Left Hand Down-Up", -.3f);
        Key_(1.7f, "Left Forearm Stretch", .2f, "Right Forearm Stretch", .4f, "Right Hand Down-Up", -.2f, "Left Hand Down-Up", 0);
        Key_(2.2f, "Left Forearm Stretch", .3f, "Right Forearm Stretch", .3f);
        Partner("Suspect Kneel Cuffed", new Vector3(0, 0, .55f), 0);

        // O18 lift up: rise from the kneel pulling the suspect up by the arm
        DefPosed("Police Lift Up", 1.0f);
        Key_(0, KneelRight, Spine(.3f), Head(-.3f), Arms(-.5f, -.6f, .3f, -.2f));
        Key_(.5f, Crouch, Head(-.1f), Arm("Left", -.3f, -.7f, .3f), Fist("Left", .7f));
        Key_(1.0f, LegsStand, Root(0), Spine(.05f), Head(0), HoldLow("Left"), Arm("Right", -.6f, .1f, .85f));

        // O19 escort walk: real walk, left hand holds the suspect's upper arm
        DefOverlay("Police Escort Walk", "Walking");
        Key_(0, Arm("Left", -.45f, -.55f, .3f), Fist("Left", .7f));
        Key_(1, Arm("Left", -.45f, -.55f, .3f));

        // O20 tackle: lunge forward low with both arms reaching
        DefPosed("Police Tackle", .9f);
        Key_(0, Stand, Spine(.2f));
        Key_(.35f, ReachForward("Left", .1f), ReachForward("Right", .1f), Spine(.6f), LungeLeft, Root(.25f, 25), Head(.3f));
        Key_(.9f, ReachForward("Left", -.1f), ReachForward("Right", -.1f), Spine(.4f), Leg("Left", -.6f, -.1f), Leg("Right", .4f, -.3f), Root(.55f, 35), Head(.2f));

        // O21 shoved fall: stagger back and sit down hard (Rowe's lesson, comic not injury)
        DefPosed("Police Shoved Fall", 1.4f);
        Key_(0, Stand);
        Key_(.25f, Spine(-.25f), Head(.3f), Arms(.1f, -.3f, .8f), Leg("Left", .1f, .8f), Root(.05f, -10));
        Key_(.7f, SitOnGround, Spine(-.1f), Head(.1f), Arms(-.5f, .55f, .9f));
        Key_(1.4f, SitOnGround, Spine(-.05f), Head(-.05f, .2f), Arms(-.5f, .55f, .9f));

        // O22 get up from sitting
        DefPosed("Police Get Up", 1.2f);
        Key_(0, SitOnGround, Spine(-.05f), Arms(-.5f, .55f, .9f));
        Key_(.5f, Crouch, Spine(.4f), Arms(-.55f, -.5f, .8f));
        Key_(1.2f, Stand);

        // O23 lift barrier off the stack (barrier prop attaches at .55)
        DefPosed("Police Lift Barrier", 1.2f);
        Key_(0, Stand);
        Key_(.55f, Bend, Arms(-.45f, -.75f, .9f), Fists(.5f));
        Key_(1.2f, LegsStand, Root(.02f), Spine(-.06f), Head(0), HoldLow("Left"), HoldLow("Right"));

        // O24 carry walk: real walk, both hands holding the barrier at the waist
        DefOverlay("Police Carry Walk", "Walking");
        Key_(0, HoldLow("Left"), HoldLow("Right"), Fists(.5f), Spine(-.06f));
        Key_(1, HoldLow("Left"), HoldLow("Right"));

        // O25 set barrier down (prop released at .6)
        DefPosed("Police Set Barrier", 1.1f);
        Key_(0, Stand, HoldLow("Left"), HoldLow("Right"), Spine(-.06f), Fists(.5f));
        Key_(.6f, Bend, Arms(-.45f, -.75f, .9f));
        Key_(1.1f, Stand);

        // O26 push back: two-handed shove forward
        DefPosed("Police Push Back", .9f);
        Key_(0, Stand, Spine(.1f), Leg("Right", .9f, 1f), Leg("Left", .2f, .75f));
        Key_(.25f, Arms(-.35f, -.55f, -.3f), Spine(-.02f), "Left Hand Down-Up", .6f, "Right Hand Down-Up", .6f);
        Key_(.5f, ReachForward("Left", -.05f), ReachForward("Right", -.05f), Spine(.3f), Root(.06f));
        Key_(.9f, Stand);

        // O27 raise a fallen barrier: bend, grip, stand it upright
        DefPosed("Police Raise Barrier", 1.4f);
        Key_(0, Stand);
        Key_(.5f, Bend, Arms(-.5f, -.7f, .9f), Fists(.5f));
        Key_(1.0f, Leg("Left", .3f, .7f), Leg("Right", .3f, .7f), Root(.1f), Spine(.25f), ReachForward("Left", -.1f), ReachForward("Right", -.1f));
        Key_(1.4f, Stand);

        // O34 enter car: open the door, duck in
        DefPosed("Police Enter Car", 1.2f);
        Key_(0, Stand);
        Key_(.35f, Arm("Right", -.3f, -.7f, .6f), Fist("Right", .5f), Spine(0, 0, .2f), Head(0, .2f));
        Key_(.8f, Spine(.45f, .15f), Head(-.2f), Leg("Left", -.2f, .4f), Root(.25f), ArmsDown);
        Key_(1.2f, Spine(.5f, .2f), Sit);

        // O35 exit car: rise out of the seat and step
        DefPosed("Police Exit Car", 1.0f);
        Key_(0, Sit, Spine(.5f, .2f), Head(-.2f));
        Key_(.5f, Leg("Left", -.2f, .5f), Leg("Right", .1f, .7f), Root(.2f), Spine(.3f), Arm("Right", -.3f, -.7f, .6f));
        Key_(1.0f, Stand);

        // O36 seat suspect: right hand on his head, guide him down into the back seat
        DefPosed("Police Seat Suspect", 1.4f);
        Key_(0, Stand, HoldLow("Left"));
        Key_(.4f, Arm("Right", .1f, -.8f, .4f), Spine(.15f));
        Key_(1.0f, Arm("Right", -.15f, -.9f, .55f), Spine(.35f), Root(.1f), Leg("Left", .1f, .7f));
        Key_(1.4f, Stand);
        Partner("Suspect Into Car", new Vector3(0, 0, .6f), 0);

        // O39 desk write: custody sergeant writing in the ledger (loop)
        DefPosed("Desk Write", 2.0f, loop: true);
        Key_(0, Stand, Spine(.25f), Head(-.3f), Arm("Right", -.45f, -.6f, .3f, -.1f), Arm("Left", -.5f, -.5f, .3f, .2f));
        Key_(.5f, "Right Arm Twist In-Out", .1f, "Right Hand In-Out", .3f);
        Key_(1.0f, "Right Arm Twist In-Out", -.15f, "Right Hand In-Out", -.2f);
        Key_(1.5f, "Right Arm Twist In-Out", .05f, "Right Hand In-Out", .2f, Head(-.25f, .1f));

        // ── suspects / supporters ───────────────────────────────────────────
        // S1 drink a pint (loop; pint prop in the right hand)
        DefPosed("Suspect Drink", 3.2f, loop: true);
        Key_(0, Stand, Arm("Right", -.5f, -.5f, .0f), Fist("Right", .5f), LegsWide);
        Key_(.9f, Arm("Right", -.3f, -.6f, -.85f), Head(.35f));
        Key_(1.4f, Arm("Right", -.25f, -.6f, -.9f), Head(.4f));
        Key_(2.0f, Arm("Right", -.5f, -.5f, .0f), Head(0, .3f));
        Key_(3.2f, Head(0, -.1f));

        // S2 shout: amber suspect, arms flung, chest out (loop)
        DefPosed("Suspect Shout", 1.6f, loop: true);
        Key_(0, Stand, LegsWide, Spine(.1f), Arms(-.2f, -.3f, .35f), Head(.15f));
        Key_(.4f, Arms(.15f, -.15f, .7f), Spine(-.1f), Head(.3f), "Jaw Close", -1f);
        Key_(.8f, Arms(-.2f, -.3f, .35f), Spine(.1f), Head(.1f), "Jaw Close", 0f);
        Key_(1.2f, Arm("Right", -.05f, -.85f, .85f), Fist("Right", .9f), Head(.25f), "Jaw Close", -1f);

        // S4 throw a glass overhand (glass released at .55)
        DefPosed("Suspect Throw", 1.0f);
        Key_(0, Stand, Arm("Right", -.5f, -.5f, 0f), Fist("Right", .5f));
        Key_(.35f, Arm("Right", .55f, .45f, -.4f), Spine(-.1f, 0, .35f), Leg("Left", .2f, .9f));
        Key_(.55f, Arm("Right", .1f, -1f, .95f), Spine(.3f, 0, -.3f), Head(.1f));
        Key_(1.0f, Stand);

        // S5 calm down: lower the arms, shrug, turn away
        DefPosed("Suspect Calm Down", 2.0f);
        Key_(0, Stand, Arms(-.2f, -.3f, .35f));
        Key_(.6f, ArmsDown, Head(-.15f));
        Key_(1.1f, Arms(-.4f, -.35f, .2f, .5f), "Left Shoulder Down-Up", .3f, "Right Shoulder Down-Up", .3f, Head(-.05f, 0, .2f));
        Key_(1.5f, ArmsDown, "Left Shoulder Down-Up", -.5f, "Right Shoulder Down-Up", -.5f, Head(-.1f, .3f));
        Key_(2.0f, Stand, Head(-.05f, .4f));

        // S6 shove an officer
        DefPosed("Suspect Shove", .8f);
        Key_(0, Stand, Leg("Left", .2f, .75f));
        Key_(.25f, Arms(-.35f, -.55f, -.3f), Spine(-.05f));
        Key_(.45f, ReachForward("Left", -.05f), ReachForward("Right", -.05f), Spine(.35f), Root(.05f));
        Key_(.8f, Stand, Head(.15f));

        // S7 seized: arm twisted behind, bent forward
        DefPosed("Suspect Seized", .8f);
        Key_(0, Stand);
        Key_(.3f, Arm("Right", -.5f, .5f, .5f), Spine(.3f), Head(-.1f));
        Key_(.8f, BehindBack("Right"), Arm("Left", -.3f, -.4f, .5f), Spine(.55f), Head(-.25f), Leg("Left", .2f, .75f), Root(.1f));

        // S8 kneel cuffed (loop): on one knee, hands behind the back, head down
        DefPosed("Suspect Kneel Cuffed", 2.4f, loop: true);
        Key_(0, KneelRight, BehindBack("Left"), BehindBack("Right"), Spine(.3f), Head(-.35f));
        Key_(1.2f, Spine(.25f), Head(-.3f, .15f));
        Key_(2.4f, Spine(.3f), Head(-.35f));

        // S9 cuffed walk: real walk with the hands cuffed behind the back, head down
        DefOverlay("Suspect Cuffed Walk", "Walking");
        Key_(0, BehindBack("Left"), BehindBack("Right"), Head(-.2f));
        Key_(1, BehindBack("Left"), BehindBack("Right"));

        // S9b cuffed stand (idle while waiting with the escort)
        DefPosed("Suspect Cuffed Stand", 3f, loop: true);
        Key_(0, Stand, BehindBack("Left"), BehindBack("Right"), Head(-.2f));
        Key_(1.5f, Head(-.1f, .25f), Spine(.05f));
        Key_(3f, Head(-.2f), Spine(0));

        // O19b escort stand: officer idle with a hand on the suspect's arm
        DefPosed("Police Escort Stand", 3f, loop: true);
        Key_(0, Stand, Arm("Left", -.45f, -.55f, .3f), Fist("Left", .7f));
        Key_(1.5f, Head(0, .2f));
        Key_(3f, Head(0, 0));

        // S12 into the car: duck the head and sit into the back seat
        DefPosed("Suspect Into Car", 1.4f);
        Key_(0, Stand, BehindBack("Left"), BehindBack("Right"), Head(-.2f));
        Key_(.6f, Spine(.5f), Head(-.4f), Leg("Left", -.2f, .5f), Root(.2f));
        Key_(1.4f, Sit, Spine(.2f), Head(-.2f));

        // S13 custody bench: slumped sitting (loop)
        DefPosed("Suspect Bench Sit", 4f, loop: true);
        Key_(0, Sit, Spine(.25f), Head(-.25f), Arms(-.55f, -.55f, .3f));
        Key_(2f, Head(-.1f, .3f), Spine(.2f));
        Key_(4f, Head(-.25f), Spine(.25f));

        // S14 push on a barrier (loop)
        DefPosed("Supporter Push Barrier", 1.4f, loop: true);
        Key_(0, Stand, Spine(.35f), Leg("Left", .1f, .7f), Leg("Right", .9f, .95f), Root(.1f), Arms(-.55f, -.8f, .5f), Head(.2f));
        Key_(.7f, Spine(.45f), Root(.13f), "Left Forearm Stretch", .8f, "Right Forearm Stretch", .8f, Head(.3f));
        Key_(1.4f, Spine(.35f), Root(.1f), "Left Forearm Stretch", .5f, "Right Forearm Stretch", .5f, Head(.2f));

        // S15 pull a barrier aside (the client's example): grab low, heave back
        DefPosed("Supporter Pull Barrier", 1.6f);
        Key_(0, Stand);
        Key_(.5f, Bend, Arms(-.45f, -.75f, .9f), Fists(.6f));
        Key_(1.0f, Leg("Left", .1f, .8f), Leg("Right", .9f, 1f), Root(.1f, -8), Spine(-.2f), HoldLow("Left"), HoldLow("Right"), Head(.2f));
        Key_(1.6f, Stand, Spine(-.1f));

        // S16 march chant: real walk with the right fist pumping
        DefOverlay("March Chant", "Walking");
        Key_(0, Arm("Right", .65f, -.2f, .2f), Fist("Right", .9f), Head(.15f));
        Key_(.5f, Arm("Right", .9f, -.2f, .9f));
        Key_(1, Arm("Right", .65f, -.2f, .2f));

        // S17 leader waves the group off: "leave it, come on"
        DefPosed("Leader Wave Off", 1.6f);
        Key_(0, Stand);
        Key_(.4f, Arm("Right", .25f, -.5f, .5f), Spine(0, 0, .3f), Head(0, .5f));
        Key_(.8f, Arm("Right", .2f, .2f, .6f), Head(0, .55f));
        Key_(1.2f, Arm("Right", .25f, -.5f, .5f));
        Key_(1.6f, Stand, Head(0, .3f));
    }
}
#endif
