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

/// <summary>What a staff login may do. Admin = shop owner (everything). PickupAgent = sees only the pickups assigned to them.</summary>
public enum StaffRole { Admin, PickupAgent }

/// <summary>Active = the agent currently responsible. The others are history and are never deleted.</summary>
public enum AssignmentStatus { Active, Reassigned, Completed, Cancelled }

/// <summary>Who chose or changed an answer.</summary>
public enum ChangeSource { Customer, PickupAgent, Admin }

/// <summary>What an inspection photo shows: the phone itself, or the seller's identity proof.</summary>
public enum EvidenceKind { PhonePhoto, IdProof }

/// <summary>Pictures next to brands and models: none (letters and icons), built-in artwork, or the owner's uploads.</summary>
public enum CatalogueImageMode { None, Static, Uploaded }

/// <summary>What a one-time code confirms.</summary>
public enum OtpPurpose { Arrival, Payment }
