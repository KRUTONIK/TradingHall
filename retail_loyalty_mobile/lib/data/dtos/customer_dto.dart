import 'package:retail_loyalty_mobile/data/dtos/json_read.dart';

class CustomerDto {
  final int id;
  final String phone;
  final String name;
  final double bonusBalance;

  const CustomerDto({
    required this.id,
    required this.phone,
    required this.name,
    required this.bonusBalance,
  });

  factory CustomerDto.fromJson(Map<String, dynamic> json) => CustomerDto(
        id: JsonRead.integer(json, 'id'),
        phone: JsonRead.string(json, 'phone'),
        name: JsonRead.string(json, 'name'),
        bonusBalance: JsonRead.decimal(json, 'bonusBalance'),
      );
}
