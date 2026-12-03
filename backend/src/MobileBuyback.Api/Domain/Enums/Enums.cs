namespace MobileBuyback.Api.Domain.Enums;

/// <summary>Lifecycle of a buyback request. Stored as text in the database.</summary>
public enum RequestStatus { New, UnderReview, OfferMade, Accepted, Rejected, Completed, Cancelled }

public enum QuestionCategory { Screen, Body, Battery, Functionality, Repair, WaterDamage, Warranty, Accessories, Eligibility, Other }

public enum SelectionType { Single, Multiple }

/// <summary>What a pricing rule does when its condition option is selected.</summary>
public enum RuleKind { Deduction, Bonus, ManualReview, Ineligible }

public enum ValueKind { Fixed, Percentage }

public enum QuoteOutcome { Estimated, ManualReviewRequired, Ineligible }

public enum PaymentMethod { Cash, Upi, BankTransfer, Other }

public enum PickupStatus { Requested, Confirmed, Completed, Cancelled }
