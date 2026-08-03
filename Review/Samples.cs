namespace CodeReviewAssistant.Review;

// Three snippets written for this demo so there is something to click on.
// They are made up, not taken from any real codebase.
public class Sample
{
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string Language { get; set; } = "";
    public string Blurb { get; set; } = "";
    public string Code { get; set; } = "";
}

public static class Samples
{
    public static List<Sample> All = new List<Sample>
    {
        new Sample
        {
            Key = "orders",
            Name = "Order processing",
            Language = "C#",
            Blurb = "One method doing far too much.",
            Code =
"""
public class OrderService
{
    public decimal ProcessOrder(int customerId, string productCode, int quantity, string couponCode, bool isRush, string notes)
    {
        decimal temp = 0;
        // decimal oldTotal = GetLegacyTotal(customerId);

        if (customerId > 0)
        {
            if (quantity > 0)
            {
                if (productCode != null)
                {
                    var product = _db.Products.Find(productCode);
                    temp = product.Price * quantity;

                    if (quantity > 50)
                    {
                        temp = temp * 0.85m;
                    }

                    if (couponCode == "SAVE20")
                    {
                        temp = temp - (temp * 0.20m);
                    }

                    if (isRush)
                    {
                        temp = temp + 24.99m;
                    }

                    temp = temp * 1.08m;
                    Console.WriteLine("total is " + temp);

                    var order = new Order();
                    order.CustomerId = customerId;
                    order.Total = temp;
                    order.CreatedUtc = DateTime.UtcNow;
                    _db.Orders.Add(order);
                    _db.SaveChanges();

                    try
                    {
                        _email.Send(customerId, "Your order is confirmed");
                    }
                    catch (Exception ex)
                    {
                    }

                    // TODO: handle the split-shipment case before release
                }
            }
        }

        return temp;
    }
}
"""
        },

        new Sample
        {
            Key = "cart",
            Name = "Cart totals",
            Language = "JavaScript",
            Blurb = "Copy-paste and vague names.",
            Code =
"""
function calc(items, user_id, discountRate, taxRate, shippingZone, isMember, promoFlag) {
  let data = 0;
  let x = 0;

  for (let i = 0; i < items.length; i++) {
    data = data + items[i].price * items[i].qty;
  }

  if (isMember) {
    data = data - data * 0.1;
  }

  if (promoFlag) {
    data = data - data * discountRate;
  }

  const shipping_cost = shippingZone === 3 ? 15.5 : 7.25;
  data = data + shipping_cost;

  console.log("subtotal", data);

  x = data * taxRate;
  console.log("tax", x);

  return data + x;
}
"""
        },

        new Sample
        {
            Key = "invite",
            Name = "Invite expiry check",
            Language = "Python",
            Blurb = "Small, guarded and well named.",
            Code =
"""
INVITE_LIFETIME_DAYS = 14


def is_invite_still_valid(invite, now):
    # An invite that was already accepted cannot be reused, even inside the window.
    if invite is None:
        return False

    if invite.accepted_at is not None:
        return False

    expires_at = invite.created_at + timedelta(days=INVITE_LIFETIME_DAYS)
    return now < expires_at
"""
        }
    };

    public static Sample? Find(string key)
    {
        return All.FirstOrDefault(s => s.Key == key);
    }
}
