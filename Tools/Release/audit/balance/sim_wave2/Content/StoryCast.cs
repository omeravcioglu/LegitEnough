using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>A scripted visit from a handcrafted recurring character (design doc §8).</summary>
    public sealed class StoryBeat
    {
        public string StoryId = "";
        public string BeatId = "";
        public int CustomerId;
        /// <summary>Someone who walks in with the customer and does the talking first.</summary>
        public int? CompanionId;
        public string CountryId = Countries.France;
        public int Offer;
        public bool WaitsInShop = true;
        public string DestinationCity = "";
        /// <summary>Lines said before the request. Prefix "C:" for the companion.</summary>
        public string[] Opening = Array.Empty<string>();
        public string Request;
        public string Motivation;
        public string OfferLine;
        public string SuccessMessage;
        public string FailureMessage;
        /// <summary>First day this beat may happen.</summary>
        public int EarliestDay = 1;
        public float ArrivalMinute = 9 * 60 + 12;

        // Optional extras used by the demo's scripted day.
        /// <summary>The most they'll pay when haggled with (0 = the offer is all they have).</summary>
        public int Reservation;
        public bool Urgent;
        /// <summary>Game minutes from walking in to the deadline (0 = the usual rules).</summary>
        public int DeadlineMinutes;
        /// <summary>Extra patience on top of the usual story bonus.</summary>
        public float PatienceMultiplier = 1f;
        /// <summary>What they say when the player turns them down (null = their usual line).</summary>
        public string DeclineReply;

        // Campaign beats (spec_campaign 5.2).
        /// <summary><see cref="CountryId"/> value: resolved at the counter to the best owned, accepting country.</summary>
        public const string AnyCountry = "*";
        /// <summary>No job: the opening lines, then <see cref="Choices"/>, then they leave.</summary>
        public bool TalkOnly;
        public StoryChoice[] Choices = Array.Empty<StoryChoice>();
        /// <summary>Applied if patience runs out at the choice (null = they just leave).</summary>
        public string TimeoutChoiceId;
        /// <summary>An AnyCountry offer is at least the resolved country's base passport price times this.</summary>
        public float OfferScale = 1f;
        /// <summary>An AnyCountry beat's haggling room: reservation = resolved offer + this (0 = no extra).</summary>
        public int ReservationOverOffer;

        /// <summary>A copy to resolve tokens in (the factory's beat stays as saved).</summary>
        public StoryBeat Clone() => (StoryBeat)MemberwiseClone();
    }

    /// <summary>A reply the player can pick in a talk-only story visit.</summary>
    public sealed class StoryChoice
    {
        public string Id = "";
        public string Text = "";
        public string[] Reply = Array.Empty<string>();
        /// <summary>Cash it costs (0 = free). Disabled when the cash box can't cover it.</summary>
        public int Cost;
    }

    /// <summary>Handcrafted characters. Ids from 10000 up so they never collide with generated ones.</summary>
    public static class StoryCast
    {
        public const int SamirId = 10001;
        public const int YoussefId = 10002;
        public const string Brothers = "brothers";
        public const string SamirBeatId = "samir";

        /// <summary>
        /// A job beat of the full game's handcrafted story (not the demo's scripted day): the brothers,
        /// and the campaign's accountant and singer (R2). Talk-only beats never reach a verdict.
        /// </summary>
        public static bool IsStoryBeat(StoryBeat beat) =>
            beat != null && !beat.TalkOnly && (beat.StoryId == Brothers || beat.StoryId == CampaignCast.Accountant || beat.StoryId == CampaignCast.Singer);

        /// <summary>
        /// Story customers always write back, and only the passport decides: no border dice, no heat roll.
        /// The same rule as the demo's Samir (<see cref="DemoCast.SamirOutcome"/>).
        /// </summary>
        public static OutcomeKind Verdict(float finalQuality) =>
            finalQuality >= Balance.StoryPassQuality ? OutcomeKind.Success : OutcomeKind.Failed;

        public static IEnumerable<CustomerProfile> CreateProfiles()
        {
            var samir = new CustomerProfile
            {
                Id = SamirId,
                Seed = 10001,
                StoryId = Brothers,
                Primary = Trait.Nervous,
                Secondary = Trait.Cooperative,
                Motivation = Motivation.FamilyReunion,
                VoicePitch = 0.9f,
                Stats = new PersonalityStats { Patience = 0.75f, Cooperation = 0.8f, Trust = 0.6f, Wealth = 0.15f, Desperation = 0.8f, Risk = 0.15f },
                Identity = new Identity
                {
                    Surname = "HADDAD", GivenNames = "SAMIR", Sex = Sex.Male, DateOfBirth = new DateTime(1970, 11, 23),
                    PlaceOfBirth = "TUNIS", HeightCm = 174, EyeColor = EyeColor.DarkBrown,
                },
                Look = new Appearance
                {
                    SkinTone = 3, Face = FaceShape.Oval, FaceWidth = 0.76f, Hair = HairStyle.Short, HairColor = 0,
                    FacialHair = FacialHair.Mustache, Eyes = EyeColor.DarkBrown, EyeSize = 1.05f, NoseSize = 1.1f,
                    MouthWidth = 0.95f, BrowThickness = 1.2f, Age = 37, Build = 1f, Top = TopStyle.Jacket,
                    // The red jacket and mustache make him recognisable from the door (design doc §8).
                    TopColor = 13, InnerColor = 4, Glasses = new List<GlassesStyle> { GlassesStyle.Square },
                },
                Slip = new List<SlipLine>
                {
                    new SlipLine("Name", "Samir Haddad"),
                    new SlipLine("Born", "23 November 1970"),
                    new SlipLine("Place of birth", "Tunis"),
                    new SlipLine("Sex", "M"),
                    new SlipLine("Height", "174 cm"),
                },
            };
            samir.Behavior = Personality.DeriveBehavior(samir.Primary, samir.Secondary, samir.Stats);
            yield return samir;

            var youssef = new CustomerProfile
            {
                Id = YoussefId,
                Seed = 10002,
                StoryId = Brothers,
                Primary = Trait.Quiet,
                Secondary = Trait.Suspicious,
                Motivation = Motivation.Employment,
                VoicePitch = 0.82f,
                Stats = new PersonalityStats { Patience = 0.6f, Cooperation = 0.55f, Trust = 0.45f, Wealth = 0.3f, Desperation = 0.6f, Risk = 0.2f },
                Identity = new Identity
                {
                    Surname = "HADDAD", GivenNames = "YOUSSEF", Sex = Sex.Male, DateOfBirth = new DateTime(1978, 4, 17),
                    PlaceOfBirth = "TUNIS", HeightCm = 181, EyeColor = EyeColor.Brown,
                },
                Look = new Appearance
                {
                    SkinTone = 3, Face = FaceShape.Square, FaceWidth = 0.8f, Hair = HairStyle.Curly, HairColor = 0,
                    FacialHair = FacialHair.Beard, Eyes = EyeColor.Brown, EyeSize = 0.95f, NoseSize = 1.15f,
                    MouthWidth = 1f, BrowThickness = 1.35f, Age = 30, Build = 1.1f, Top = TopStyle.Hoodie,
                    TopColor = 1, InnerColor = 0,
                },
                Slip = new List<SlipLine>
                {
                    new SlipLine("Name", "HADDAD, Youssef"),
                    new SlipLine("Born", "1978-04-17"),
                    new SlipLine("Place of birth", "Tunis"),
                    new SlipLine("Sex", "Male"),
                    new SlipLine("Height", "1.81 m"),
                },
            };
            youssef.Behavior = Personality.DeriveBehavior(youssef.Primary, youssef.Secondary, youssef.Stats);
            yield return youssef;
        }

        /// <summary>Day 1: the very first customer.</summary>
        public static StoryBeat SamirArrives() => new StoryBeat
        {
            StoryId = Brothers,
            BeatId = SamirBeatId,
            CustomerId = SamirId,
            CountryId = Countries.France,
            Offer = 450,
            DestinationCity = "Lyon",
            Opening = new[] { "Is this... the place? A man at the cafe said you could help." },
            Request = "I need a French passport.",
            Motivation = "My wife and daughter are in Lyon. I haven't seen them in two years.",
            OfferLine = "I have $450. It's everything I have.",
            SuccessMessage = "It worked. I'm with my family. Thank you.",
            FailureMessage = "They stopped me at the airport. I never even saw the plane. Why did you do this to me?",
            EarliestDay = 1,
            ArrivalMinute = 9 * 60 + 10,
        };

        /// <summary>Twenty days after Samir's good news, he comes back with his brother.</summary>
        public static StoryBeat BrotherArrives(int earliestDay) => new StoryBeat
        {
            StoryId = Brothers,
            BeatId = "youssef",
            CustomerId = YoussefId,
            CompanionId = SamirId,
            CountryId = Countries.France,
            Offer = 500,
            DestinationCity = "Lyon",
            Opening = new[] { "C:Remember me? You helped me.", "C:This is my brother, Youssef. He needs your help now." },
            Request = "Same as him. French.",
            Motivation = "There's work in Lyon. Samir found it for me.",
            OfferLine = "$500. We saved it together.",
            SuccessMessage = "We are all in Lyon now. My brother says you are a magician. I say thank you.",
            FailureMessage = "They stopped me at the border. Samir trusted you. I don't know what to tell him.",
            EarliestDay = earliestDay,
            ArrivalMinute = 11 * 60,
        };
    }

    /// <summary>
    /// Every full-game story beat from one factory, so a save can store a beat as (id, earliest day,
    /// arrival minute) and rebuild the rest (talk-only choices included).
    /// </summary>
    public static class StoryBeats
    {
        /// <summary>The beat with this id, first possible on <paramref name="earliestDay"/>; null for an unknown id.</summary>
        public static StoryBeat Create(string beatId, int earliestDay)
        {
            StoryBeat b;
            switch (beatId)
            {
                case StoryCast.SamirBeatId: b = StoryCast.SamirArrives(); break;
                case "youssef": return StoryCast.BrotherArrives(earliestDay);
                default: b = CampaignCast.Beat(beatId); break;
            }
            if (b != null) b.EarliestDay = earliestDay;
            return b;
        }
    }
}
