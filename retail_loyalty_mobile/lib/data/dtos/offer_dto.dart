import 'package:retail_loyalty_mobile/data/dtos/json_read.dart';

class OfferDto {
  final int id;
  final String statusType;
  final String? code;
  final int? ownerCustomerId;
  final String name;
  final String? description;
  final DateTime startDate;
  final DateTime endDate;
  final String discountType;
  final double discountValue;
  final String bonusAccrualType;
  final double bonusValue;
  final String applicability;
  final int? targetProductId;
  final int? targetCategoryId;
  final double minReceiptAmount;
  final String? ownerCustomerPhone;
  final String? targetProductName;
  final String? targetCategoryName;
  final String? targetText;

  const OfferDto({
    required this.id,
    required this.statusType,
    required this.code,
    required this.ownerCustomerId,
    required this.name,
    required this.description,
    required this.startDate,
    required this.endDate,
    required this.discountType,
    required this.discountValue,
    required this.bonusAccrualType,
    required this.bonusValue,
    required this.applicability,
    required this.targetProductId,
    required this.targetCategoryId,
    required this.minReceiptAmount,
    required this.ownerCustomerPhone,
    required this.targetProductName,
    required this.targetCategoryName,
    required this.targetText,
  });

  factory OfferDto.fromJson(Map<String, dynamic> json) => OfferDto(
        id: JsonRead.integer(json, 'id'),
        statusType: JsonRead.string(json, 'statusType'),
        code: JsonRead.nullableString(json, 'code'),
        ownerCustomerId: JsonRead.nullableInteger(json, 'ownerCustomerId'),
        name: JsonRead.string(json, 'name'),
        description: JsonRead.nullableString(json, 'description'),
        startDate: JsonRead.dateTime(json, 'startDate'),
        endDate: JsonRead.dateTime(json, 'endDate'),
        discountType: JsonRead.string(json, 'discountType'),
        discountValue: JsonRead.decimal(json, 'discountValue'),
        bonusAccrualType: JsonRead.string(json, 'bonusAccrualType'),
        bonusValue: JsonRead.decimal(json, 'bonusValue'),
        applicability: JsonRead.string(json, 'applicability'),
        targetProductId: JsonRead.nullableInteger(json, 'targetProductId'),
        targetCategoryId: JsonRead.nullableInteger(json, 'targetCategoryId'),
        minReceiptAmount: JsonRead.decimal(json, 'minReceiptAmount'),
        ownerCustomerPhone: JsonRead.nullableString(json, 'ownerCustomerPhone'),
        targetProductName: JsonRead.nullableString(json, 'targetProductName'),
        targetCategoryName: JsonRead.nullableString(json, 'targetCategoryName'),
        targetText: JsonRead.nullableString(json, 'targetText'),
      );
}
