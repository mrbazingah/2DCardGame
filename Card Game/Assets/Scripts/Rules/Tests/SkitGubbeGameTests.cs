using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class SkitGubbeGameTests
{
    // Ids of the first suit, named after their value
    const int Ace = 0, Two = 1, Three = 2, Four = 3, Ten = 9, King = 12;
    const int SecondSuit = 13;

    SkitGubbeGame CreateGame(int cardsPerPlayer = 3, int seed = 1, bool canChance = true)
    {
        return new SkitGubbeGame(cardsPerPlayer, canChance, new Random(seed));
    }

    List<int> GetAllCards(SkitGubbeGame game)
    {
        List<int> cards = new List<int>(game.GetDeck());

        for (int player = 0; player < 2; player++)
        {
            cards.AddRange(game.GetHand(player));
            cards.AddRange(game.GetOverSideCards(player));
            cards.AddRange(game.GetUnderSideCards(player));
        }

        return cards;
    }

    int GetStarter(int[] firstHand, int[] secondHand)
    {
        SkitGubbeGame game = CreateGame();
        SetHand(game, 0, firstHand);
        SetHand(game, 1, secondHand);
        game.StartGame();
        return game.GetCurrentPlayer();
    }

    void SetHand(SkitGubbeGame game, int player, int[] cards)
    {
        game.GetHand(player).Clear();
        game.GetHand(player).AddRange(cards);
    }

    #region Card Values
    [TestCase(Ace, 14)]
    [TestCase(Two, 2)]
    [TestCase(Ten, 10)]
    [TestCase(King, 13)]
    [TestCase(SecondSuit + Ace, 14)]
    [TestCase(51, 13)]
    public void CardIdGivesTheRightValue(int card, int expectedValue)
    {
        Assert.AreEqual(expectedValue, SkitGubbeGame.GetCardValue(card));
    }
    #endregion

    #region Deal
    // 20 is the lobby's max and uses up the whole deck
    [TestCase(1, 38)]
    [TestCase(3, 34)]
    [TestCase(20, 0)]
    public void DealGivesEveryoneTheRightAmount(int cardsPerPlayer, int expectedDeckCount)
    {
        SkitGubbeGame game = CreateGame(cardsPerPlayer);

        for (int player = 0; player < 2; player++)
        {
            Assert.AreEqual(cardsPerPlayer, game.GetHand(player).Count);
            Assert.AreEqual(3, game.GetOverSideCards(player).Count);
            Assert.AreEqual(3, game.GetUnderSideCards(player).Count);
        }

        Assert.AreEqual(expectedDeckCount, game.GetDeck().Count);
    }

    [Test]
    public void EveryCardExistsExactlyOnce()
    {
        CollectionAssert.AreEquivalent(Enumerable.Range(0, 52), GetAllCards(CreateGame()));
    }

    [Test]
    public void DifferentSeedsGiveDifferentDeals()
    {
        CollectionAssert.AreNotEqual(GetAllCards(CreateGame(seed: 1)), GetAllCards(CreateGame(seed: 2)));
    }
    #endregion

    #region Who Begins
    [Test]
    public void NobodyHasTheTurnBeforeTheGameStarts()
    {
        Assert.AreEqual(-1, CreateGame().GetCurrentPlayer());
    }

    [Test]
    public void LowestHandCardBegins()
    {
        Assert.AreEqual(0, GetStarter(new[] { Three, King }, new[] { Four, King }));
        Assert.AreEqual(1, GetStarter(new[] { Four, King }, new[] { King, Three }));
    }

    [Test]
    public void TwosAndTensDoNotCount()
    {
        Assert.AreEqual(1, GetStarter(new[] { Two, Ten, King }, new[] { Four }));
    }

    [Test]
    public void AceCountsAsHigh()
    {
        Assert.AreEqual(1, GetStarter(new[] { Ace }, new[] { King }));
    }

    [Test]
    public void HandWithOnlyTwosAndTensLosesToAnyOtherCard()
    {
        Assert.AreEqual(1, GetStarter(new[] { Two, Ten }, new[] { Ace }));
    }

    [Test]
    public void FirstPlayerBeginsOnATie()
    {
        Assert.AreEqual(0, GetStarter(new[] { Three }, new[] { SecondSuit + Three }));
    }
    #endregion

    #region Swap Phase
    // Player 0 has Three, Four and King in hand, and Two, Ten and Ace as over side cards
    SkitGubbeGame CreateSwapGame()
    {
        SkitGubbeGame game = CreateGame();
        SetHand(game, 0, new[] { Three, Four, King });
        SetHand(game, 1, new[] { SecondSuit + Four });
        game.GetOverSideCards(0).Clear();
        game.GetOverSideCards(0).AddRange(new[] { Two, Ten, Ace });
        return game;
    }

    [Test]
    public void SwappedCardsTakeEachOthersPlace()
    {
        SkitGubbeGame game = CreateSwapGame();
        Assert.IsTrue(game.SwapCards(0, Four, Two));
        CollectionAssert.AreEqual(new[] { Three, Two, King }, game.GetHand(0));
        CollectionAssert.AreEqual(new[] { Four, Ten, Ace }, game.GetOverSideCards(0));
    }

    [TestCase(0, King + SecondSuit, Two)] // Not in the hand
    [TestCase(0, Three, King)] // Not an over side card
    [TestCase(0, Two, Three)] // The wrong way around
    [TestCase(1, Three, Two)] // The other player's cards
    [TestCase(-1, Three, Two)]
    public void SwapWithCardsYouDoNotHaveIsRefused(int player, int handCard, int overSideCard)
    {
        SkitGubbeGame game = CreateSwapGame();
        Assert.IsFalse(game.SwapCards(player, handCard, overSideCard));
        CollectionAssert.AreEqual(new[] { Three, Four, King }, game.GetHand(0));
        CollectionAssert.AreEqual(new[] { Two, Ten, Ace }, game.GetOverSideCards(0));
    }

    [Test]
    public void ReadyPlayerCanNotSwapButTheOtherCan()
    {
        SkitGubbeGame game = CreateSwapGame();
        Assert.IsTrue(game.SetReady(0));
        Assert.IsFalse(game.CanSwap(0));
        Assert.IsFalse(game.SwapCards(0, Four, Two));
        Assert.IsTrue(game.CanSwap(1));
    }

    [Test]
    public void GameStartsWhenBothAreReady()
    {
        SkitGubbeGame game = CreateSwapGame();
        game.SetReady(1);
        Assert.AreEqual(-1, game.GetCurrentPlayer());
        game.SetReady(0);
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void PressingReadyTwiceDoesNotStartTheGame()
    {
        SkitGubbeGame game = CreateSwapGame();
        game.SetReady(0);
        Assert.IsFalse(game.SetReady(0));
        Assert.IsFalse(game.SetReady(-1));
        Assert.AreEqual(-1, game.GetCurrentPlayer());
    }

    [Test]
    public void SwappingAwayTheLowestCardChangesWhoBegins()
    {
        SkitGubbeGame game = CreateSwapGame();
        game.SwapCards(0, Three, Two);
        game.SwapCards(0, Four, Ten);
        game.SetReady(0);
        game.SetReady(1);
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void NoSwapsOrReadyAfterTheStart()
    {
        SkitGubbeGame game = CreateSwapGame();
        game.StartGame();
        Assert.IsFalse(game.SwapCards(0, Four, Two));
        Assert.IsFalse(game.SetReady(0));
    }

    [Test]
    public void NoSwapsOrReadyAfterSomeoneHasWon()
    {
        SkitGubbeGame game = CreateLastCardGame(King);
        game.PlayCard(0, King);
        Assert.AreEqual(0, game.GetWinner());
        Assert.IsFalse(game.CanSwap(1));
        Assert.IsFalse(game.SetReady(1));
    }
    #endregion

    // Player 0 has the turn, with exactly this hand and pile
    SkitGubbeGame CreateStartedGame(int[] hand, int[] pile, int cardsPerPlayer = 3, bool canChance = true)
    {
        SkitGubbeGame game = CreateGame(cardsPerPlayer, canChance: canChance);
        SetHand(game, 0, new int[0]);
        SetHand(game, 1, new int[0]);
        game.StartGame();

        SetHand(game, 0, hand);
        game.GetPile().AddRange(pile);
        return game;
    }

    #region What Is Allowed
    [TestCase(Four, SecondSuit + Four, true)]
    [TestCase(Four, King, true)]
    [TestCase(King, Four, false)]
    [TestCase(King, Ace, true)]
    [TestCase(Ace, King, false)]
    [TestCase(Ace, Two, true)]
    [TestCase(Ace, Ten, true)]
    [TestCase(Two, Three, true)]
    public void CardMustMatchOrBeatThePile(int pileTop, int card, bool expected)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { card }, new[] { pileTop });
        Assert.AreEqual(expected, game.PlayCard(0, card));
    }

    [Test]
    public void AnyCardCanBePlayedOnAnEmptyPile()
    {
        Assert.IsTrue(CreateStartedGame(new[] { Three }, new int[0]).PlayCard(0, Three));
    }

    [Test]
    public void PlayedCardMovesFromHandToPile()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, King }, new[] { Three });
        game.PlayCard(0, Four);

        CollectionAssert.DoesNotContain(game.GetHand(0), Four);
        CollectionAssert.AreEqual(new[] { Three, Four }, game.GetPile());
    }

    [Test]
    public void RefusedCardChangesNothing()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new[] { King });
        int deckCount = game.GetDeck().Count;
        game.PlayCard(0, Four);

        CollectionAssert.AreEqual(new[] { Four }, game.GetHand(0));
        CollectionAssert.AreEqual(new[] { King }, game.GetPile());
        Assert.AreEqual(deckCount, game.GetDeck().Count);
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotPlayOnTheOtherPlayersTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new int[0]);
        SetHand(game, 1, new[] { King });
        Assert.IsFalse(game.PlayCard(1, King));
    }

    [Test]
    public void CannotPlayACardYouDoNotHave()
    {
        Assert.IsFalse(CreateStartedGame(new[] { Four }, new int[0]).PlayCard(0, King));
    }

    // -1 is also what GetCurrentPlayer returns before the start
    [TestCase(0)]
    [TestCase(-1)]
    public void CannotPlayBeforeTheGameStarts(int player)
    {
        SkitGubbeGame game = CreateGame();
        Assert.IsFalse(game.PlayCard(player, game.GetHand(0)[0]));
    }
    #endregion

    #region Turn and Discard
    [Test]
    public void NormalCardPassesTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new int[0]);
        game.PlayCard(0, Four);
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void TurnGoesBackToTheFirstPlayer()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new int[0]);
        SetHand(game, 1, new[] { King });
        game.PlayCard(0, Four);
        game.PlayCard(1, King);
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void TwoKeepsTheTurnAndThePile()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Two }, new[] { King });
        game.PlayCard(0, Two);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        CollectionAssert.AreEqual(new[] { King, Two }, game.GetPile());
    }

    [Test]
    public void TenDiscardsThePileAndKeepsTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Ten }, new[] { Four, King });
        game.PlayCard(0, Ten);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.IsEmpty(game.GetPile());
    }

    [Test]
    public void FourOfAKindDiscardsThePileAndKeepsTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new[] { Three, Four + 13, Four + 26, Four + 39 });
        game.PlayCard(0, Four);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.IsEmpty(game.GetPile());
    }

    [TestCase(Three, Four + 13, Four + 26)]
    [TestCase(Four + 13, Two, Four + 26, Four + 39)]
    public void FewerThanFourInARowDoesNotDiscard(params int[] pile)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, pile);
        game.PlayCard(0, Four);

        Assert.AreEqual(1, game.GetCurrentPlayer());
        Assert.AreEqual(pile.Length + 1, game.GetPile().Count);
    }
    #endregion

    #region Refill
    [Test]
    public void HandIsRefilledFromTheDeck()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, King, Ace }, new int[0]);
        int deckCount = game.GetDeck().Count;
        game.PlayCard(0, Four);

        Assert.AreEqual(3, game.GetHand(0).Count);
        Assert.AreEqual(deckCount - 1, game.GetDeck().Count);
    }

    // Singleplayer skips this refill, which is a bug there
    [TestCase(Two)]
    [TestCase(Ten)]
    [TestCase(Four)]
    public void EmptyHandIsRefilledWhenYouPlayAgain(int card)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { card }, new[] { Four + 13, Four + 26, Four + 39 }, 1);
        game.PlayCard(0, card);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.AreEqual(1, game.GetHand(0).Count);
    }

    [Test]
    public void HandAboveTheHandSizeDoesNotDraw()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Three, Four, King, Ace, Ten }, new int[0]);
        game.PlayCard(0, Three);
        Assert.AreEqual(4, game.GetHand(0).Count);
    }

    [Test]
    public void EmptyDeckGivesNoCards()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, King, Ace }, new int[0]);
        game.GetDeck().Clear();
        Assert.IsTrue(game.PlayCard(0, Four));
        Assert.AreEqual(2, game.GetHand(0).Count);
    }
    #endregion

    #region Same Value and End Turn
    [Test]
    public void MoreOfTheSameValueKeepsTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, King }, new int[0]);
        game.PlayCard(0, Four);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.IsTrue(game.PlayCard(0, Four + 13));
    }

    [TestCase(King)]
    [TestCase(Two)]
    [TestCase(Ten)]
    public void OnlyTheSameValueCanFollow(int otherCard)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, otherCard }, new int[0]);
        game.PlayCard(0, Four);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.IsFalse(game.PlayCard(0, otherCard));
    }

    [Test]
    public void LastCardOfTheValuePassesTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, King }, new int[0]);
        game.GetDeck().Clear();
        game.PlayCard(0, Four);

        Assert.IsTrue(game.PlayCard(0, Four + 13));
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void DrawingTheSameValueDoesNotKeepTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, King, Ace }, new int[0]);
        game.GetDeck().Clear();
        game.GetDeck().Add(Four + 13);
        game.PlayCard(0, Four);

        CollectionAssert.Contains(game.GetHand(0), Four + 13);
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void PlayingAllFourLetsYouPlayAnythingNext()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, Four + 26, Four + 39, King }, new int[0]);
        game.PlayCard(0, Four);
        game.PlayCard(0, Four + 13);
        game.PlayCard(0, Four + 26);
        game.PlayCard(0, Four + 39);

        Assert.IsEmpty(game.GetPile());
        Assert.IsFalse(game.EndTurn(0));
        Assert.IsTrue(game.PlayCard(0, King));
    }

    [Test]
    public void HavingAnotherTwoStillLetsYouPlayAnythingNext()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Two, Two + 13, King }, new int[0]);
        game.PlayCard(0, Two);

        Assert.IsFalse(game.EndTurn(0));
        Assert.IsTrue(game.PlayCard(0, King));
    }

    [Test]
    public void EndingTheTurnLetsTheOtherPlayerPlayAnyValue()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, King }, new int[0]);
        SetHand(game, 1, new[] { King + 13 });
        game.PlayCard(0, Four);

        Assert.IsTrue(game.EndTurn(0));
        Assert.AreEqual(1, game.GetCurrentPlayer());
        Assert.IsTrue(game.PlayCard(1, King + 13));
    }

    [Test]
    public void CannotEndTheTurnBeforePlaying()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13 }, new int[0]);
        Assert.IsFalse(game.EndTurn(0));
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotEndTheOtherPlayersTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, King }, new int[0]);
        game.PlayCard(0, Four);
        Assert.IsFalse(game.EndTurn(1));
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }
    #endregion

    #region Pick Up
    [Test]
    public void PickingUpMovesThePileToTheHandAndPassesTheTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Three, Four }, new[] { Ten - 1, King });

        Assert.IsTrue(game.PickUpPile(0, Three));
        CollectionAssert.AreEquivalent(new[] { Three, Four, Ten - 1, King }, game.GetHand(0));
        Assert.IsEmpty(game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [TestCase(Ace)]
    [TestCase(Two)]
    [TestCase(Ten)]
    public void CannotPickUpWithAPlayableCard(int playableCard)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, playableCard }, new[] { King });

        Assert.IsFalse(game.PickUpPile(0, Four));
        Assert.AreEqual(2, game.GetHand(0).Count);
        CollectionAssert.AreEqual(new[] { King }, game.GetPile());
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotPickUpAnEmptyPile()
    {
        Assert.IsFalse(CreateStartedGame(new[] { Four }, new int[0]).PickUpPile(0, Four));
    }

    [Test]
    public void CannotPickUpWhenYouCanFollowWithTheSameValue()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, Three }, new int[0]);
        game.PlayCard(0, Four);
        Assert.IsFalse(game.PickUpPile(0, Three));
    }

    [Test]
    public void CannotPickUpWithACardYouDoNotHave()
    {
        Assert.IsFalse(CreateStartedGame(new[] { Four }, new[] { King }).PickUpPile(0, Three));
    }

    [Test]
    public void CannotPickUpOnTheOtherPlayersTurn()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new[] { King });
        SetHand(game, 1, new[] { Three });
        Assert.IsFalse(game.PickUpPile(1, Three));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void CannotPickUpBeforeTheGameStarts(int player)
    {
        SkitGubbeGame game = CreateGame();
        Assert.IsFalse(game.PickUpPile(player, game.GetHand(0)[0]));
    }
    #endregion

    #region Chance Card
    // Player 0 has only a four, which can't be played on the pile. The next card in the deck is known.
    SkitGubbeGame CreateChanceGame(int chanceCard, params int[] pile)
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, pile);
        game.GetDeck().Clear();
        game.GetDeck().Add(chanceCard);
        return game;
    }

    [Test]
    public void PlayableChanceCardGoesOnThePileAndPassesTheTurn()
    {
        SkitGubbeGame game = CreateChanceGame(Ace, King);

        Assert.IsTrue(game.PlayChanceCard(0));
        CollectionAssert.AreEqual(new[] { King, Ace }, game.GetPile());
        CollectionAssert.AreEqual(new[] { Four }, game.GetHand(0));
        Assert.IsEmpty(game.GetDeck());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void UnplayableChanceCardMakesYouTakeThePileAndTheCard()
    {
        SkitGubbeGame game = CreateChanceGame(Three, King);

        Assert.IsTrue(game.PlayChanceCard(0));
        CollectionAssert.AreEquivalent(new[] { Four, King, Three }, game.GetHand(0));
        Assert.IsEmpty(game.GetPile());
        Assert.IsEmpty(game.GetDeck());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void ChanceTwoLetsYouPlayAgain()
    {
        SkitGubbeGame game = CreateChanceGame(Two, King);
        game.PlayChanceCard(0);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        CollectionAssert.AreEqual(new[] { King, Two }, game.GetPile());
    }

    [TestCase(Ten, King)]
    [TestCase(King, King + 13, King + 26, King + 39)]
    public void ChanceCardCanDiscardThePile(int chanceCard, params int[] pile)
    {
        SkitGubbeGame game = CreateChanceGame(chanceCard, pile);
        game.PlayChanceCard(0);

        Assert.AreEqual(0, game.GetCurrentPlayer());
        Assert.IsEmpty(game.GetPile());
    }

    [Test]
    public void CannotChanceWithAPlayableCard()
    {
        SkitGubbeGame game = CreateChanceGame(Ace, Three);

        Assert.IsFalse(game.PlayChanceCard(0));
        Assert.AreEqual(1, game.GetDeck().Count);
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotChanceWithAnEmptyDeck()
    {
        SkitGubbeGame game = CreateChanceGame(Ace, King);
        game.GetDeck().Clear();
        Assert.IsFalse(game.PlayChanceCard(0));
    }

    [Test]
    public void CannotChanceWhenTheSettingIsOff()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new[] { King }, canChance: false);
        Assert.IsFalse(game.PlayChanceCard(0));
    }

    [Test]
    public void CannotChanceOnTheOtherPlayersTurn()
    {
        SkitGubbeGame game = CreateChanceGame(Ace, King);
        SetHand(game, 1, new[] { Three });
        Assert.IsFalse(game.PlayChanceCard(1));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void CannotChanceBeforeTheGameStarts(int player)
    {
        Assert.IsFalse(CreateGame().PlayChanceCard(player));
    }
    #endregion

    #region Side Cards
    // Player 0 has the turn with an empty hand, and the deck is empty
    SkitGubbeGame CreateSideCardGame(int[] overSide, int[] underSide, params int[] pile)
    {
        SkitGubbeGame game = CreateStartedGame(new int[0], pile);
        game.GetDeck().Clear();
        game.GetOverSideCards(0).Clear();
        game.GetOverSideCards(0).AddRange(overSide);
        game.GetUnderSideCards(0).Clear();
        game.GetUnderSideCards(0).AddRange(underSide);
        return game;
    }

    [Test]
    public void OverSideCardCanBePlayedWithAnEmptyHand()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { Four, King }, new[] { Ace }, Three);

        Assert.IsTrue(game.PlayCard(0, King));
        CollectionAssert.AreEqual(new[] { Four }, game.GetOverSideCards(0));
        CollectionAssert.AreEqual(new[] { Three, King }, game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotPlayAnOverSideCardWithCardsInHand()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { King }, new[] { Ace });
        SetHand(game, 0, new[] { Four });
        Assert.IsFalse(game.PlayCard(0, King));
    }

    [Test]
    public void OverSideCardMustFitThePile()
    {
        Assert.IsFalse(CreateSideCardGame(new[] { Four, Ace }, new[] { Ace + 13 }, King).PlayCard(0, Four));
    }

    [Test]
    public void OverSideCardCanFollowWhenATwoEmptiesTheHand()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { King }, new[] { Ace });
        SetHand(game, 0, new[] { Two });

        Assert.IsTrue(game.PlayCard(0, Two));
        Assert.IsTrue(game.PlayCard(0, King));
    }

    // Only the hand counts for playing several of the same value
    [Test]
    public void SameValueInTheOverSideCardsDoesNotKeepTheTurn()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { Four, Four + 13 }, new[] { Ace });
        game.PlayCard(0, Four);
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void PickingUpWithAnOverSideCardTakesOnlyThatCard()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { Three, Four }, new[] { Ace }, King);

        Assert.IsTrue(game.PickUpPile(0, Three));
        CollectionAssert.AreEquivalent(new[] { King, Three }, game.GetHand(0));
        CollectionAssert.AreEqual(new[] { Four }, game.GetOverSideCards(0));
        Assert.IsEmpty(game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotPickUpWithAPlayableOverSideCard()
    {
        Assert.IsFalse(CreateSideCardGame(new[] { Three, Ace }, new[] { Four }, King).PickUpPile(0, Three));
    }

    [Test]
    public void UnderSideCardThatFitsIsPlayed()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Four, Ace, Three }, King);

        Assert.IsTrue(game.PlayUnderSideCard(0, 1));
        CollectionAssert.AreEqual(new[] { Four, Three }, game.GetUnderSideCards(0));
        CollectionAssert.AreEqual(new[] { King, Ace }, game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    // Blind, so this happens even if another under side card would have fit
    [Test]
    public void UnderSideCardThatDoesNotFitMakesYouTakeThePile()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Four, Ace }, King);

        Assert.IsTrue(game.PlayUnderSideCard(0, 0));
        CollectionAssert.AreEquivalent(new[] { King, Four }, game.GetHand(0));
        CollectionAssert.AreEqual(new[] { Ace }, game.GetUnderSideCards(0));
        Assert.IsEmpty(game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void BlindTwoLetsYouPlayAgain()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Two, Four }, King);
        game.PlayUnderSideCard(0, 0);
        Assert.AreEqual(0, game.GetCurrentPlayer());
    }

    [Test]
    public void CannotPlayAnUnderSideCardWithCardsInHand()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Ace });
        SetHand(game, 0, new[] { Four });
        Assert.IsFalse(game.PlayUnderSideCard(0, 0));
    }

    [Test]
    public void CannotPlayAnUnderSideCardWithOverSideCardsLeft()
    {
        Assert.IsFalse(CreateSideCardGame(new[] { Four }, new[] { Ace }).PlayUnderSideCard(0, 0));
    }

    // A client could otherwise find out its own hidden cards by guessing ids
    [Test]
    public void UnderSideCardCannotBePlayedById()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Four }, King);
        Assert.IsFalse(game.PlayCard(0, Four));
        Assert.IsFalse(game.PickUpPile(0, Four));
    }

    [TestCase(-1)]
    [TestCase(1)]
    public void UnderSideCardMustExist(int index)
    {
        Assert.IsFalse(CreateSideCardGame(new int[0], new[] { Ace }).PlayUnderSideCard(0, index));
    }

    [Test]
    public void CannotPlayAnUnderSideCardOnTheOtherPlayersTurn()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Ace });
        game.GetOverSideCards(1).Clear();
        Assert.IsFalse(game.PlayUnderSideCard(1, 0));
    }

    [Test]
    public void CannotPlayAnUnderSideCardBeforeTheGameStarts()
    {
        Assert.IsFalse(CreateGame().PlayUnderSideCard(-1, 0));
    }
    #endregion

    #region Winning
    // The card is the only one player 0 has left
    SkitGubbeGame CreateLastCardGame(int card, params int[] pile)
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new int[0], pile);
        SetHand(game, 0, new[] { card });
        return game;
    }

    [Test]
    public void PlayingYourLastCardWins()
    {
        SkitGubbeGame game = CreateLastCardGame(King, Three);
        Assert.AreEqual(-1, game.GetWinner());

        game.PlayCard(0, King);
        Assert.AreEqual(0, game.GetWinner());
    }

    [Test]
    public void LastUnderSideCardCanWin()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { King }, Three);
        game.PlayUnderSideCard(0, 0);
        Assert.AreEqual(0, game.GetWinner());
    }

    [TestCase(Two)]
    [TestCase(Ten)]
    [TestCase(Ace)]
    public void LastCardThatIsSpecialTakesThePileInstead(int card)
    {
        SkitGubbeGame game = CreateLastCardGame(card, Three, King);

        Assert.IsTrue(game.PlayCard(0, card));
        Assert.AreEqual(-1, game.GetWinner());
        CollectionAssert.AreEquivalent(new[] { Three, King, card }, game.GetHand(0));
        Assert.IsEmpty(game.GetPile());
        Assert.AreEqual(1, game.GetCurrentPlayer());
    }

    [Test]
    public void LastUnderSideCardThatIsSpecialTakesThePileInstead()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Ten }, King);
        game.PlayUnderSideCard(0, 0);

        Assert.AreEqual(-1, game.GetWinner());
        CollectionAssert.AreEquivalent(new[] { King, Ten }, game.GetHand(0));
    }

    [Test]
    public void LastCardCanWinWithFourOfAKind()
    {
        SkitGubbeGame game = CreateLastCardGame(King, King + 13, King + 26, King + 39);
        game.PlayCard(0, King);
        Assert.AreEqual(0, game.GetWinner());
    }

    [Test]
    public void FourAcesDoNotSaveYouFromTakingThePile()
    {
        SkitGubbeGame game = CreateLastCardGame(Ace, Ace + 13, Ace + 26, Ace + 39);
        game.PlayCard(0, Ace);

        Assert.AreEqual(-1, game.GetWinner());
        Assert.AreEqual(4, game.GetHand(0).Count);
    }

    [Test]
    public void NobodyWinsWithUnderSideCardsLeft()
    {
        SkitGubbeGame game = CreateSideCardGame(new[] { King }, new[] { Four });
        game.PlayCard(0, King);
        Assert.AreEqual(-1, game.GetWinner());
    }

    [Test]
    public void LastUnderSideCardThatDoesNotFitDoesNotWin()
    {
        SkitGubbeGame game = CreateSideCardGame(new int[0], new[] { Four }, King);
        game.PlayUnderSideCard(0, 0);
        Assert.AreEqual(-1, game.GetWinner());
    }

    [Test]
    public void NobodyCanPlayAfterTheGameIsWon()
    {
        SkitGubbeGame game = CreateLastCardGame(King);
        SetHand(game, 1, new[] { Ace });
        game.PlayCard(0, King);

        Assert.AreEqual(-1, game.GetCurrentPlayer());
        Assert.IsFalse(game.PlayCard(1, Ace));
    }

    [Test]
    public void NobodyCanEndTheTurnAfterWinningWithTheSameValue()
    {
        SkitGubbeGame game = CreateLastCardGame(King);
        SetHand(game, 0, new[] { King, King + 13 });
        game.PlayCard(0, King);
        game.PlayCard(0, King + 13);

        Assert.AreEqual(0, game.GetWinner());
        Assert.IsFalse(game.EndTurn(-1));
    }
    #endregion

    #region What to Show
    [Test]
    public void LastPileHasTheTenThatDiscardedIt()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Ten }, new[] { Three, King });
        game.PlayCard(0, Ten);
        CollectionAssert.AreEqual(new[] { Three, King, Ten }, game.GetLastPile());
    }

    [Test]
    public void LastPileHasTheCardYouPickedUpWith()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four }, new[] { King });
        game.PickUpPile(0, Four);
        CollectionAssert.AreEqual(new[] { King, Four }, game.GetLastPile());
    }

    [Test]
    public void LastPileHasTheChanceCardThatDidNotFit()
    {
        SkitGubbeGame game = CreateChanceGame(Three, King);
        game.PlayChanceCard(0);
        CollectionAssert.AreEqual(new[] { King, Three }, game.GetLastPile());
    }

    [Test]
    public void CanEndTurnOnlyWithMoreOfTheSameValue()
    {
        SkitGubbeGame game = CreateStartedGame(new[] { Four, Four + 13, King }, new int[0]);
        Assert.IsFalse(game.CanEndTurn(0));

        game.PlayCard(0, Four);
        Assert.IsTrue(game.CanEndTurn(0));
        Assert.IsFalse(game.CanEndTurn(1));
    }

    [Test]
    public void CanChanceOnlyWithNothingPlayable()
    {
        Assert.IsTrue(CreateChanceGame(Ace, King).CanChance(0));
        Assert.IsFalse(CreateChanceGame(Ace, King).CanChance(1));
        Assert.IsFalse(CreateChanceGame(Ace, Three).CanChance(0));
    }

    [TestCase(Three, false)]
    [TestCase(King, true)]
    [TestCase(King + 13, true)]
    [TestCase(Ace, true)]
    [TestCase(Two, true)]
    [TestCase(Ten, true)]
    public void CanPlayCardsThatFitOnThePile(int card, bool expected)
    {
        Assert.AreEqual(expected, SkitGubbeGame.CanPlay(card, new List<int> { Three, King }, false));
    }

    [Test]
    public void CanPlayAnythingOnAnEmptyPile()
    {
        Assert.IsTrue(SkitGubbeGame.CanPlay(Three, new List<int>(), false));
    }

    [TestCase(Four + 13, true)]
    [TestCase(King, false)]
    [TestCase(Two, false)]
    [TestCase(Ten, false)]
    public void CanOnlyPlayTheSameValueWhenFollowing(int card, bool expected)
    {
        Assert.AreEqual(expected, SkitGubbeGame.CanPlay(card, new List<int> { Four }, true));
    }
    #endregion

    #region Full Games
    [Test]
    public void RandomGamesAlwaysEndWithAWinner()
    {
        for (int seed = 0; seed < 100; seed++)
        {
            Random random = new Random(seed);
            SkitGubbeGame game = CreateGame(seed % 5 + 1, seed);
            game.StartGame();

            for (int move = 0; move < 100000 && game.GetWinner() == -1; move++)
            {
                Assert.IsTrue(TryRandomMove(game, random), "Stuck in game " + seed);

                List<int> cards = GetAllCards(game);
                cards.AddRange(game.GetPile());
                Assert.AreEqual(cards.Count, cards.Distinct().Count(), "Duplicated card in game " + seed);
            }

            Assert.AreNotEqual(-1, game.GetWinner(), "No winner in game " + seed);
        }
    }

    // Returns false if the player whose turn it is has nothing they are allowed to do
    bool TryRandomMove(SkitGubbeGame game, Random random)
    {
        int player = game.GetCurrentPlayer();
        if (random.Next(2) == 0 && (game.EndTurn(player) || game.PlayChanceCard(player))) { return true; }

        List<int> cards = game.GetHand(player).Concat(game.GetOverSideCards(player)).OrderBy(card => random.Next()).ToList();

        return cards.Any(card => game.PlayCard(player, card))
            || cards.Any(card => game.PickUpPile(player, card))
            || game.PlayUnderSideCard(player, 0);
    }
    #endregion
}
