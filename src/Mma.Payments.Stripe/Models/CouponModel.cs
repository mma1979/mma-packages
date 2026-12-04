namespace Mma.Payments.Stripe.Models
{
    public class CouponModel
    {
        public decimal Percent { get; set; }
        public string Duration { get; set; }
        public int DurationInMonth { get; set; }
    }
}
