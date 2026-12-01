using System;
using System.Collections.Generic;

namespace LegitEnough.Sim
{
    /// <summary>
    /// The campaign's handcrafted people (spec_campaign 5.1) and their beats (5.3-5.6). Registered only in
    /// campaign sessions; ids from 10201 up, clear of StoryCast (10001+) and DemoCast.
    /// </summary>
    public static class CampaignCast
    {
        public const int MarekId = 10201, VukoId = 10202, MiraId = 10203, CastellId = 10204, VargaId = 10205, RId = 10206;

        public const string Accountant = "accountant";
        public const string Singer = "singer";
        public const string Law = "law";
        public const string R = "r";

        // Beat ids.
        public const string Marek = "marek", Vuko = "vuko", Mira = "mira", Castell = "castell";
        public const string YoussefAlone = "youssef_alone", RVisit = "r_visit", Varga = "varga";

        // Arc keys and states (CampaignState.Arcs).
        public const string ArcBrothers = "brothers", ArcYoussef = "youssef", ArcAccountant = Accountant, ArcSinger = Singer;

        public static bool IsCampaignCast(int customerId) => customerId >= MarekId && customerId <= RId;

        public static IEnumerable<CustomerProfile> CreateProfiles()
        {
            yield return Make(new CustomerProfile
            {
                Id = MarekId,
                Seed = MarekId,
                StoryId = Accountant,
                Primary = Trait.Nervous,
                Secondary = Trait.Suspicious,
                Motivation = Motivation.EscapingDebt,
                VoicePitch = 1.0f,
                Stats = new PersonalityStats { Patience = 0.55f, Cooperation = 0.7f, Trust = 0.35f, Wealth = 0.6f, Desperation = 0.85f, Risk = 0.4f },
                Identity = new Identity
                {
                    Surname = "NOVAK", GivenNames = "MAREK", Sex = Sex.Male, DateOfBirth = new DateTime(1961, 2, 9),
                    PlaceOfBirth = "BRNO", HeightCm = 169, EyeColor = EyeColor.Gray,
                },
                Look = new Appearance
                {
                    SkinTone = 1, Face = FaceShape.Round, FaceWidth = 0.8f, Hair = HairStyle.SidePart, HairColor = 2,
                    FacialHair = FacialHair.None, Eyes = EyeColor.Gray, EyeSize = 0.95f, NoseSize = 1.05f, MouthWidth = 0.9f,
                    BrowThickness = 0.9f, Age = 47, Build = 1.05f, Top = TopStyle.Suit, TopColor = 4, InnerColor = 10,
                    Glasses = new List<GlassesStyle> { GlassesStyle.Thick },
                },
                Slip = new List<SlipLine>
                {
                    new SlipLine("Name", "NOVAK Marek"),
                    new SlipLine("Born", "09/02/1961"),
                    new SlipLine("Place of birth", "Brno"),
                    new SlipLine("Sex", "M"),
                    new SlipLine("Height", "169"),
                },
            });

            yield return Make(new CustomerProfile
            {
                Id = VukoId,
                Seed = VukoId,
                StoryId = Accountant,
                Primary = Trait.Aggressive,
                Secondary = Trait.Wealthy,
                Motivation = Motivation.Criminal,
                VoicePitch = 0.75f,
                Stats = new PersonalityStats { Patience = 0.45f, Cooperation = 0.3f, Trust = 0.2f, Wealth = 0.8f, Desperation = 0.1f, Risk = 0.7f },
                Identity = new Identity
                {
                    Surname = "VUKOVIC", GivenNames = "DRAGAN", Sex = Sex.Male, DateOfBirth = new DateTime(1969, 5, 14),
                    PlaceOfBirth = "SPLIT", HeightCm = 186, EyeColor = EyeColor.Brown,
                },
                Look = new Appearance
                {
                    SkinTone = 0, Face = FaceShape.Square, FaceWidth = 0.85f, Hair = HairStyle.Buzz, HairColor = 0,
                    FacialHair = FacialHair.Goatee, Eyes = EyeColor.Brown, BrowThickness = 1.3f, NoseSize = 1.1f,
                    Age = 39, Build = 1.25f, Top = TopStyle.Jacket, TopColor = 0, InnerColor = 0,
                },
            });

            yield return Make(new CustomerProfile
            {
                Id = MiraId,
                Seed = MiraId,
                StoryId = Singer,
                Primary = Trait.Funny,
                Secondary = Trait.Impatient,
                Motivation = Motivation.PersonalSafety,
                VoicePitch = 1.3f,
                Stats = new PersonalityStats { Patience = 0.5f, Cooperation = 0.75f, Trust = 0.5f, Wealth = 0.7f, Desperation = 0.7f, Risk = 0.3f },
                Identity = new Identity
                {
                    Surname = "SOLANO", GivenNames = "MIRA", Sex = Sex.Female, DateOfBirth = new DateTime(1979, 7, 30),
                    PlaceOfBirth = "VALPARAISO", HeightCm = 168, EyeColor = EyeColor.Brown,
                },
                Look = new Appearance
                {
                    SkinTone = 4, Face = FaceShape.Heart, FaceWidth = 0.75f, Hair = HairStyle.Long, HairColor = 0,
                    FacialHair = FacialHair.None, Eyes = EyeColor.Brown, EyeSize = 1.05f, MouthWidth = 1.05f,
                    BrowThickness = 0.8f, Earrings = true, Scarf = true, ScarfColor = 6, Age = 29, Build = 0.95f,
                    // A coat colour no other cast member wears (Samir is 13).
                    Top = TopStyle.Coat, TopColor = 9, InnerColor = 0,
                    Glasses = new List<GlassesStyle> { GlassesStyle.Sunglasses },
                },
                Slip = new List<SlipLine>
                {
                    new SlipLine("Name", "Mira Solano"),
                    new SlipLine("Born", "30 July 1979"),
                    new SlipLine("Place of birth", "Valparaiso"),
                    new SlipLine("Sex", "F"),
                    new SlipLine("Height", "168 cm"),
                },
            });

            yield return Make(new CustomerProfile
            {
                Id = CastellId,
                Seed = CastellId,
                StoryId = Singer,
                Primary = Trait.Arrogant,
                Secondary = Trait.Wealthy,
                Motivation = Motivation.Business,
                VoicePitch = 0.85f,
                Stats = new PersonalityStats { Patience = 0.4f, Cooperation = 0.3f, Trust = 0.3f, Wealth = 0.9f, Desperation = 0.1f, Risk = 0.5f },
                Identity = new Identity
                {
                    Surname = "CASTELL", GivenNames = "LEON", Sex = Sex.Male, DateOfBirth = new DateTime(1950, 3, 2),
                    PlaceOfBirth = "MARSEILLE", HeightCm = 178, EyeColor = EyeColor.Hazel,
                },
                Look = new Appearance
                {
                    SkinTone = 1, Face = FaceShape.Long, FaceWidth = 0.74f, Hair = HairStyle.Receding, HairColor = 3,
                    FacialHair = FacialHair.Mustache, Eyes = EyeColor.Hazel, Age = 58, Build = 1.15f,
                    Top = TopStyle.Suit, TopColor = 0, InnerColor = 7, Scarf = true, ScarfColor = 12,
                    Glasses = new List<GlassesStyle> { GlassesStyle.Square },
                },
            });

            yield return Make(new CustomerProfile
            {
                Id = VargaId,
                Seed = VargaId,
                StoryId = Law,
                Primary = Trait.Suspicious,
                Secondary = Trait.Quiet,
                Motivation = Motivation.Mysterious,
                VoicePitch = 0.7f,
                Stats = new PersonalityStats { Patience = 0.9f, Cooperation = 0.4f, Trust = 0.05f, Wealth = 0.4f, Desperation = 0.1f, Risk = 0.2f },
                Identity = new Identity
                {
                    Surname = "VARGA", GivenNames = "ISTVAN", Sex = Sex.Male, DateOfBirth = new DateTime(1956, 9, 21),
                    PlaceOfBirth = "PECS", HeightCm = 182, EyeColor = EyeColor.Gray,
                },
                Look = new Appearance
                {
                    SkinTone = 1, Face = FaceShape.Square, FaceWidth = 0.8f, Hair = HairStyle.Short, HairColor = 1,
                    FacialHair = FacialHair.Stubble, Eyes = EyeColor.Gray, BrowThickness = 1.25f, Hat = HatStyle.Fedora,
                    Top = TopStyle.Coat, TopColor = 2, InnerColor = 0, Age = 52, Build = 1.05f,
                },
            });

            yield return Make(new CustomerProfile
            {
                Id = RId,
                Seed = RId,
                StoryId = R,
                Primary = Trait.Quiet,
                Secondary = Trait.Funny,
                Motivation = Motivation.Mysterious,
                VoicePitch = 0.8f,
                Stats = new PersonalityStats { Patience = 0.9f, Cooperation = 0.9f, Trust = 0.9f, Wealth = 0.5f, Desperation = 0f, Risk = 0.1f },
                Identity = new Identity
                {
                    Surname = "R.", GivenNames = "", Sex = Sex.Male, DateOfBirth = new DateTime(1941, 1, 1),
                    PlaceOfBirth = "", HeightCm = 175, EyeColor = EyeColor.Brown,
                },
                Look = new Appearance
                {
                    SkinTone = 2, Face = FaceShape.Long, FaceWidth = 0.72f, Hair = HairStyle.Receding, HairColor = 1,
                    FacialHair = FacialHair.Mustache, Eyes = EyeColor.Brown, Age = 67, Build = 0.95f,
                    Top = TopStyle.Coat, TopColor = 0, InnerColor = 5, Scarf = true, ScarfColor = 3,
                    Glasses = new List<GlassesStyle> { GlassesStyle.Round },
                },
            });
        }

        static CustomerProfile Make(CustomerProfile p)
        {
            p.Behavior = Personality.DeriveBehavior(p.Primary, p.Secondary, p.Stats);
            return p;
        }

        // ------------------------------------------------------------------ beats

        /// <summary>The campaign beat with this id (EarliestDay left at 1 for the caller to set), or null.</summary>
        public static StoryBeat Beat(string beatId) => beatId switch
        {
            Marek => MarekBeat(),
            Vuko => VukoBeat(),
            Mira => MiraBeat(),
            Castell => CastellBeat(),
            YoussefAlone => YoussefAloneBeat(),
            RVisit => RVisitBeat(),
            Varga => VargaBeat(),
            _ => null,
        };

        public static StoryBeat Create(string beatId, int earliestDay)
        {
            var b = Beat(beatId);
            if (b != null) b.EarliestDay = earliestDay;
            return b;
        }

        static StoryBeat MarekBeat() => new StoryBeat
        {
            StoryId = Accountant,
            BeatId = Marek,
            CustomerId = MarekId,
            CountryId = StoryBeat.AnyCountry,
            Offer = 600,
            OfferScale = 1.3f,
            WaitsInShop = false,
            DestinationCity = "",
            Opening = new[] { "Is the door locked? It should be locked.", "I'm an accountant. For some people at the port. Eleven years." },
            Request = "I need a passport. {country} is fine. Anywhere is fine.",
            Motivation = "Last week I found the second set of books. Then they found me finding it.",
            OfferLine = "{offer}. I counted it twice. Old habit.",
            DeclineReply = "Then I'll find someone worse. There's always someone worse.",
            SuccessMessage = "I'm somewhere warm. The second set of books is somewhere safer. If anyone asks, you never met an accountant.",
            FailureMessage = "They took me off the train at the border. My lawyer says I should cooperate. I'm sorry. I'm cooperating.",
            ArrivalMinute = 10 * 60 + 40,
        };

        static StoryBeat VukoBeat() => new StoryBeat
        {
            StoryId = Accountant,
            BeatId = Vuko,
            CustomerId = VukoId,
            TalkOnly = true,
            Opening = new[]
            {
                "Nice shop. Smells like paper.",
                "I'm looking for a friend. Accountant. Glasses. Sweats a lot.",
                "People saw him come in here. People see a lot of things.",
            },
            Request = "So. Where did he go?",
            TimeoutChoiceId = "vuko_lie",
            Choices = new[]
            {
                new StoryChoice { Id = "vuko_lie", Text = "Never seen him.", Reply = new[] { "Sure. Nobody ever has.", "If you remember something, don't." } },
                new StoryChoice { Id = "vuko_sell", Text = "He went to {country}.", Reply = new[] { "See? Easy. Here. For your trouble." } },
            },
            ArrivalMinute = 12 * 60 + 20,
        };

        static StoryBeat MiraBeat() => new StoryBeat
        {
            StoryId = Singer,
            BeatId = Mira,
            CustomerId = MiraId,
            CountryId = StoryBeat.AnyCountry,
            Offer = 1200,
            OfferScale = 2.5f,
            ReservationOverOffer = 300,
            Urgent = true,
            DeadlineMinutes = 150,
            WaitsInShop = true,
            Opening = new[] { "Don't look at the door. Look at me. Thank you.", "I sing at the Blue Lantern. Sang. The past tense starts tonight." },
            Request = "I need a passport before the five o'clock train. {country}. I've always wanted to be {adjective}.",
            Motivation = "My manager owns my contract, my flat and my name. He can keep the flat.",
            OfferLine = "{offer}. Ready by {due}, or I sing for him until I die.",
            DeclineReply = "Then I'll take the long way. It's always the long way.",
            SuccessMessage = "Sold out three nights running. Nobody here knows my old name. Keep the change. — M.",
            FailureMessage = "They held me at the station. My manager picked me up. He was very understanding. I'm back at the Blue Lantern. Come see the show. Don't.",
            ArrivalMinute = 14 * 60 + 30,
        };

        static StoryBeat CastellBeat() => new StoryBeat
        {
            StoryId = Singer,
            BeatId = Castell,
            CustomerId = CastellId,
            TalkOnly = true,
            Opening = new[]
            {
                "You must be the artist. I manage artists too.",
                "Mira tried to leave me. With your help.",
                "She's back now. Lost a week of shows. Somebody owes me for that.",
            },
            Request = "Five hundred. Call it a cancellation fee.",
            TimeoutChoiceId = "castell_refuse",
            Choices = new[]
            {
                new StoryChoice { Id = "castell_pay", Text = "Pay him.", Cost = CampaignBalance.CastellFee, Reply = new[] { "A professional. I like professionals." } },
                new StoryChoice { Id = "castell_refuse", Text = "Get out of my shop.", Reply = new[] { "I know a policeman who loves paperwork." } },
            },
            ArrivalMinute = 16 * 60 + 10,
        };

        static StoryBeat YoussefAloneBeat() => new StoryBeat
        {
            StoryId = StoryCast.Brothers,
            BeatId = YoussefAlone,
            CustomerId = StoryCast.YoussefId,
            CountryId = Countries.France,
            Offer = 350,
            Reservation = 350,
            DestinationCity = "Lyon",
            Opening = new[] { "You made a passport for Samir Haddad.", "He's in a detention centre in Marseille. His daughter asks for him every night." },
            Request = "Now you make one for me. French. And this time you do it properly.",
            Motivation = "Somebody has to look after them in Lyon. It's going to be me.",
            OfferLine = "$350. That's what's left. You owe us the rest.",
            DeclineReply = "I'll tell her that. That you said no.",
            SuccessMessage = "I'm in Lyon. I walked the girl to school today. Samir gets out in the spring. We don't forgive you. But thank you.",
            FailureMessage = "Two Haddads in a cell now. Congratulations.",
            ArrivalMinute = 11 * 60 + 40,
        };

        static StoryBeat RVisitBeat() => new StoryBeat
        {
            StoryId = R,
            BeatId = RVisit,
            CustomerId = RId,
            TalkOnly = true,
            // The opening lines are written when he walks in (CampaignText.TalkLines). Its own empty array:
            // a shared Array.Empty would alias other empty arrays in the save digest.
            Opening = new string[0],
            Request = null,
            TimeoutChoiceId = "r_coffee",
            Choices = new[]
            {
                new StoryChoice { Id = "r_why", Text = "Why did you sell?", Reply = new[] { "Got old. Got careful. In this job they're the same thing." } },
                new StoryChoice { Id = "r_coffee", Text = "Stay for a coffee?", Reply = new[] { "Your coffee? I've heard about your coffee." } },
            },
            EarliestDay = 40,
            ArrivalMinute = 11 * 60,
        };

        static StoryBeat VargaBeat() => new StoryBeat
        {
            StoryId = Law,
            BeatId = Varga,
            CustomerId = VargaId,
            TalkOnly = true,
            Opening = new[]
            {
                "Don't get up. I'm not buying.",
                "Varga. I look after this street. Mostly from a car.",
                "People talk about your shop. Too many people, too loudly.",
            },
            Request = "Keep it quiet and we never have to meet properly. Keep it loud and I come back with paperwork of my own.",
            TimeoutChoiceId = "varga_noted",
            Choices = new[]
            {
                new StoryChoice { Id = "varga_noted", Text = "Noted.", Reply = new[] { "Good. I'd hate to waste a warrant on a printer." } },
                new StoryChoice { Id = "varga_studio", Text = "We're a photo studio.", Reply = new[] { "Sure. And I'm a customer." } },
            },
            ArrivalMinute = 10 * 60 + 15,
        };
    }
}
