import 'package:retail_loyalty_mobile/data/dtos/offer_dto.dart';
import 'package:retail_loyalty_mobile/domain/models/offer.dart';

extension OfferMapper on OfferDto {
  Offer toDomain() => Offer(
        id: id,
        statusType: statusType,
        code: code,
        ownerCustomerId: ownerCustomerId,
        name: name,
        description: description,
        startDate: startDate,
        endDate: endDate,
        discountType: discountType,
        discountValue: discountValue,
        bonusAccrualType: bonusAccrualType,
        bonusValue: bonusValue,
        applicability: applicability,
        targetProductId: targetProductId,
        targetCategoryId: targetCategoryId,
        minReceiptAmount: minReceiptAmount,
        ownerCustomerPhone: ownerCustomerPhone,
        targetProductName: targetProductName,
        targetCategoryName: targetCategoryName,
        targetText: targetText,
      );
}
